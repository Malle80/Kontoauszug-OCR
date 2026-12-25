using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Windows;

namespace KontoauszugOCR;

public partial class MainWindow : Window
{
    private string? _selectedFile;
    private readonly ObservableCollection<Booking> _bookings = new();

    public MainWindow()
    {
        InitializeComponent();
        BookingsGrid.ItemsSource = _bookings;
        LoadBankSettings();
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Kontoauszug auswählen",
            Filter = "PDF und Bilder|*.pdf;*.png;*.jpg;*.jpeg;*.tif;*.tiff|Alle Dateien|*.*",
            Multiselect = false
        };
        if (dialog.ShowDialog() != true) return;
        _selectedFile = dialog.FileName;
        FileInfo.Text = Path.GetFileName(_selectedFile);
        OcrText.Clear();
        PageInfo.Text = "Datei ausgewählt. OCR kann gestartet werden.";
        StatusText.Text = "Datei geladen: " + _selectedFile;
    }

    private async void RunOcr_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedFile))
        {
            MessageBox.Show("Bitte zuerst einen Kontoauszug öffnen.", "Hinweis",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            StatusText.Text = "OCR wird vorbereitet …";
            await Task.Run(() =>
            {
                if (Path.GetExtension(_selectedFile).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                    throw new NotSupportedException("PDF-Seitenrendering ist in dieser ersten Projektstufe noch nicht integriert. Bitte vorerst ein Bild (PNG/JPG/TIFF) verwenden.");
                var tessData = Path.Combine(AppContext.BaseDirectory, "tessdata");
                if (!Directory.Exists(tessData) || !File.Exists(Path.Combine(tessData, "deu.traineddata")))
                    throw new DirectoryNotFoundException("Die deutsche OCR-Sprachdatei fehlt. Lege deu.traineddata im Ordner 'tessdata' neben der Anwendung ab.");
                using var engine = new Tesseract.TesseractEngine(tessData, "deu+eng", Tesseract.EngineMode.Default);
                using var pix = Tesseract.Pix.LoadFromFile(_selectedFile);
                using var page = engine.Process(pix);
                var spatialLines = ReadSpatialLines(page);
                var text = string.Join(Environment.NewLine, spatialLines.Select(line => line.Text));
                Dispatcher.Invoke(() =>
                {
                    OcrText.Text = text;
                    ParseSpatialBookings(spatialLines);
                });
            });
            PageInfo.Text = "OCR abgeschlossen. Text bitte prüfen.";
            StatusText.Text = "OCR abgeschlossen. Bitte erkannte Buchungen prüfen.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "OCR konnte nicht abgeschlossen werden.";
            MessageBox.Show(ex.Message, "OCR-Fehler", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static List<SpatialLine> ReadSpatialLines(Tesseract.Page page)
    {
        var words = new List<OcrWord>();
        using var iterator = page.GetIterator();
        iterator.Begin();

        do
        {
            if (iterator.TryGetBoundingBox(Tesseract.PageIteratorLevel.Word, out var bounds))
            {
                var value = iterator.GetText(Tesseract.PageIteratorLevel.Word)?.Trim();
                if (!string.IsNullOrWhiteSpace(value))
                    words.Add(new OcrWord(value, bounds.X1, bounds.Y1, bounds.Width, bounds.Height));
            }
        }
        while (iterator.Next(Tesseract.PageIteratorLevel.Word));

        // Tesseract kann Spalten nacheinander statt zeilenweise ausgeben.
        // Deshalb werden Wörter anhand ihrer Bildkoordinaten neu zu visuellen Zeilen gruppiert.
        var lines = new List<SpatialLine>();
        foreach (var word in words.OrderBy(w => w.CenterY).ThenBy(w => w.X))
        {
            var line = lines.LastOrDefault(l => Math.Abs(l.CenterY - word.CenterY) <= 12);
            if (line == null)
            {
                line = new SpatialLine();
                lines.Add(line);
            }
            line.Words.Add(word);
            line.CenterY = line.Words.Average(w => w.CenterY);
        }

        foreach (var line in lines)
        {
            line.Words.Sort((a, b) => a.X.CompareTo(b.X));
            line.Text = string.Join(" ", line.Words.Select(w => w.Text));
        }

        return lines.OrderBy(l => l.CenterY).ToList();
    }

    private void ParseSpatialBookings(List<SpatialLine> lines)
    {
        _bookings.Clear();

        var datePattern = new Regex(@"^\d{1,2}\.\d{1,2}(?:\.\d{2,4})?$");
        var amountPattern = new Regex(@"(?<amount>[0-9OIl]{1,3}(?:\.[0-9OIl]{3})*,[0-9OIl]{2})\s*(?<sign>[-+−–—])?");

        foreach (var line in lines)
        {
            // Der Betrag befindet sich bei diesen Kontoauszügen in der rechten Betragsspalte.
            var amountWord = line.Words
                .Where(w => w.X > line.Words.Max(x => x.X) * 0.65)
                .Select(w => (Word: w, Match: amountPattern.Match(w.Text)))
                .LastOrDefault(x => x.Match.Success);

            // Falls Tesseract Betrag und Minuszeichen als getrennte Wörter liefert,
            // wird die gesamte rechte Zeilenhälfte zusätzlich gemeinsam geprüft.
            var rightWords = line.Words.Where(w => w.X > line.Words.Max(x => x.X) * 0.65).ToList();
            var rightText = string.Join(" ", rightWords.Select(w => w.Text));
            var amountMatch = amountPattern.Match(rightText);
            if (!amountMatch.Success && amountWord.Match != null)
                amountMatch = amountWord.Match;
            if (!amountMatch.Success) continue;

            var normalized = amountMatch.Groups["amount"].Value
                .Replace('O', '0').Replace('I', '1').Replace('l', '1');
            if (!decimal.TryParse(normalized, NumberStyles.Number,
                    CultureInfo.GetCultureInfo("de-DE"), out var amount)) continue;
            if (amountMatch.Groups["sign"].Value is "-" or "−" or "–" or "—")
                amount = -amount;

            // Buchungsdatum steht links. Der Buchungstext folgt bis zum Feld "Wert:".
            // Keine feste X-Grenze verwenden: Sie hat bei diesem Sparkassen-Scan
            // den Text fälschlich abgeschnitten.
            var dateIndex = line.Words.FindIndex(w => datePattern.IsMatch(w.Text));
            if (dateIndex < 0) continue;

            var bookingDate = line.Words[dateIndex].Text;
            var purposeWords = new List<string>();
            string? valueDate = null;

            for (var i = dateIndex + 1; i < line.Words.Count; i++)
            {
                var token = line.Words[i].Text.Trim();
                if (token.Equals("Wert:", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("Wert", StringComparison.OrdinalIgnoreCase))
                {
                    // Wertstellungsdatum folgt meist direkt auf "Wert:".
                    if (i + 1 < line.Words.Count &&
                        Regex.IsMatch(line.Words[i + 1].Text, @"^\d{1,2}\.\d{1,2}\.\d{2,4}$"))
                        valueDate = line.Words[i + 1].Text;
                    break;
                }

                if (datePattern.IsMatch(token)) continue;
                if (amountPattern.IsMatch(token)) continue;
                purposeWords.Add(token);
            }

            var purpose = string.Join(" ", purposeWords).Trim();
            if (string.IsNullOrWhiteSpace(purpose)) continue;

            _bookings.Add(new Booking
            {
                BookingDate = bookingDate,
                ValueDate = valueDate,
                Purpose = purpose,
                Amount = amount,
                Currency = "EUR"
            });
        }
    }

    private sealed class OcrWord
    {
        public OcrWord(string text, int x, int y, int width, int height)
        {
            Text = text; X = x; Y = y; Width = width; Height = height;
        }
        public string Text { get; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public double CenterY => Y + Height / 2.0;
    }

    private sealed class SpatialLine
    {
        public List<OcrWord> Words { get; } = new();
        public double CenterY { get; set; }
        public string Text { get; set; } = "";
    }

    private void ParseBookings(string text)
    {
        _bookings.Clear();

        // Kontoauszüge haben oft getrennte OCR-Zeilen für Buchungstext, Wertstellung
        // und Betrag. Deshalb wird je Buchung der Betrag in ALLEN zugehörigen Zeilen
        // gesucht und nicht nur am Ende einer zusammengefügten Zeile.
        var bookingStart = new Regex(@"^\s*(?<date>\d{1,2}\.\d{1,2}(?:\.\d{2,4})?)\s+(?<rest>.*)$");
        var amountPattern = new Regex(@"(?<!\d)(?<amount>[0-9OIl]{1,3}(?:\.[0-9OIl]{3})*,[0-9OIl]{2})\s*(?<sign>[-+−–—])?");
        var valueDatePattern = new Regex(@"\bWert\s*:\s*(?<date>\d{1,2}\.\d{1,2}\.\d{2,4})", RegexOptions.IgnoreCase);

        var records = new List<List<string>>();
        List<string>? current = null;

        foreach (var rawLine in text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
        {
            var line = Regex.Replace(rawLine, @"\s+", " ").Trim();
            if (line.Length == 0) continue;

            var startMatch = bookingStart.Match(line);
            if (startMatch.Success)
            {
                current = new List<string> { line };
                records.Add(current);
            }
            else if (current != null)
            {
                // Auch Beträge, die Tesseract als eigene Zeile liefert, bleiben zugeordnet.
                current.Add(line);
            }
        }

        foreach (var record in records)
        {
            var amountMatches = record
                .SelectMany(line => amountPattern.Matches(line).Cast<Match>())
                .ToList();
            if (amountMatches.Count == 0) continue;

            // In einer Buchung ist der Betrag die letzte passende Zahl mit zwei Nachkommastellen.
            var amountMatch = amountMatches[^1];
            var normalizedAmount = amountMatch.Groups["amount"].Value
                .Replace('O', '0').Replace('I', '1').Replace('l', '1');
            if (!decimal.TryParse(normalizedAmount, NumberStyles.Number,
                    CultureInfo.GetCultureInfo("de-DE"), out var amount)) continue;

            var sign = amountMatch.Groups["sign"].Value;
            if (sign is "-" or "−" or "–" or "—") amount = -amount;

            var firstLineMatch = bookingStart.Match(record[0]);
            var bookingDate = firstLineMatch.Success ? firstLineMatch.Groups["date"].Value : null;
            var joined = string.Join(" ", record);
            var valueDateMatch = valueDatePattern.Match(joined);
            var valueDate = valueDateMatch.Success ? valueDateMatch.Groups["date"].Value : null;

            var purposeLines = new List<string>(record);
            purposeLines[0] = bookingStart.Replace(purposeLines[0], "", 1).Trim();
            for (var i = 0; i < purposeLines.Count; i++)
            {
                purposeLines[i] = valueDatePattern.Replace(purposeLines[i], "").Trim();
                purposeLines[i] = amountPattern.Replace(purposeLines[i], "").Trim();
            }
            var purpose = Regex.Replace(string.Join(" ", purposeLines), @"\s+", " ")
                .Trim(' ', '-', '–', '|');

            _bookings.Add(new Booking
            {
                BookingDate = bookingDate,
                ValueDate = valueDate,
                Purpose = purpose,
                Amount = amount,
                Currency = "EUR"
            });
        }
    }
    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        BookingsGrid.CommitEdit();
        BookingsGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);

        var bic = Regex.Replace(BankBicBox.Text ?? "", @"\s+", "").ToUpperInvariant();
        var iban = Regex.Replace(BankIbanBox.Text ?? "", @"\s+", "").ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(bic) || string.IsNullOrWhiteSpace(iban))
        {
            MessageBox.Show("Bitte zuerst BIC/BLZ und IBAN/Kontonummer eintragen.",
                "Bankverbindung fehlt", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (_bookings.Count == 0)
        {
            MessageBox.Show("Es sind keine Buchungen zum Export vorhanden.", "DATEV-Export",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SaveBankSettings(bic, iban);
        var dialog = new SaveFileDialog
        {
            Filter = "DATEV ASCII-Weiterverarbeitungsdatei (*.csv)|*.csv",
            FileName = "DATEV_Kontoumsaetze.csv"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var output = new List<string>();
            foreach (var booking in _bookings.OrderBy(b => ParseDateForSort(b.BookingDate, b.ValueDate)))
            {
                var fields = Enumerable.Repeat("", 34).ToArray();
                fields[0] = bic;                                      // Feld 1: BIC/BLZ
                fields[1] = iban;                                     // Feld 2: IBAN/Kontonummer
                fields[4] = FormatDate(booking.ValueDate);            // Feld 5: Valuta
                fields[5] = FormatBookingDate(booking.BookingDate, booking.ValueDate); // Feld 6: Buchungsdatum
                fields[6] = booking.Amount.ToString("0.00", CultureInfo.GetCultureInfo("de-DE")); // Feld 7

                var remaining = (booking.Purpose ?? "").Trim();
                for (var i = 0; i < 4 && remaining.Length > 0; i++)
                {
                    var take = Math.Min(27, remaining.Length);
                    if (take < remaining.Length)
                    {
                        var split = remaining.LastIndexOf(' ', take - 1, take);
                        if (split > 0) take = split;
                    }
                    fields[11 + i] = remaining[..take].Trim();        // Felder 12-15
                    remaining = remaining[take..].TrimStart();
                }
                fields[16] = string.IsNullOrWhiteSpace(booking.Currency) ? "EUR" : booking.Currency; // Feld 17
                output.Add(string.Join(";", fields.Select(EscapeDatevField)));
            }

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            File.WriteAllText(dialog.FileName,
                string.Join("\r\n", output) + "\r\n", Encoding.GetEncoding(1252));
            StatusText.Text = $"DATEV-Datei exportiert: {dialog.FileName}";
            MessageBox.Show($"{output.Count} Buchungen wurden exportiert.",
                "DATEV-Export abgeschlossen", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "DATEV-Exportfehler", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string EscapeDatevField(string? value) =>
        "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";

    private static string FormatDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        if (DateTime.TryParseExact(value,
            new[] { "dd.MM.yyyy", "d.M.yyyy", "dd.MM.yy", "d.M.yy", "dd.MM", "d.M" },
            CultureInfo.GetCultureInfo("de-DE"), DateTimeStyles.None, out var date))
        {
            if (value.Count(c => c == '.') == 1)
                date = new DateTime(DateTime.Now.Year, date.Month, date.Day);
            return date.ToString("dd.MM.yyyy", CultureInfo.GetCultureInfo("de-DE"));
        }
        return value;
    }

    private static string FormatBookingDate(string? bookingDate, string? valueDate)
    {
        if (!string.IsNullOrWhiteSpace(bookingDate) &&
            bookingDate.Count(c => c == '.') == 1 &&
            DateTime.TryParseExact(valueDate,
                new[] { "dd.MM.yyyy", "d.M.yyyy", "dd.MM.yy", "d.M.yy" },
                CultureInfo.GetCultureInfo("de-DE"), DateTimeStyles.None, out var value))
        {
            if (DateTime.TryParseExact(bookingDate,
                new[] { "dd.MM", "d.M" }, CultureInfo.GetCultureInfo("de-DE"),
                DateTimeStyles.None, out var dayMonth))
                return new DateTime(value.Year, dayMonth.Month, dayMonth.Day)
                    .ToString("dd.MM.yyyy", CultureInfo.GetCultureInfo("de-DE"));
        }
        return FormatDate(bookingDate);
    }

    private static DateTime ParseDateForSort(string? bookingDate, string? valueDate)
    {
        var effectiveDate = FormatBookingDate(bookingDate, valueDate);
        if (DateTime.TryParseExact(effectiveDate,
            new[] { "dd.MM.yyyy", "d.M.yyyy", "dd.MM.yy", "d.M.yy" },
            CultureInfo.GetCultureInfo("de-DE"), DateTimeStyles.None, out var date))
            return date;
        return DateTime.MaxValue;
    }

    private static string GetSettingsPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "KontoauszugOCR", "bank-settings.json");

    private void LoadBankSettings()
    {
        try
        {
            var path = GetSettingsPath();
            if (!File.Exists(path)) return;
            var settings = JsonSerializer.Deserialize<BankSettings>(File.ReadAllText(path));
            if (settings == null) return;
            BankBicBox.Text = settings.Bic ?? "";
            BankIbanBox.Text = settings.Iban ?? "";
        }
        catch { /* Fehlerhafte Einstellungsdatei ignorieren. */ }
    }

    private static void SaveBankSettings(string bic, string iban)
    {
        var path = GetSettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(new BankSettings { Bic = bic, Iban = iban }));
    }

    private sealed class BankSettings
    {
        public string? Bic { get; set; }
        public string? Iban { get; set; }
    }
}

public sealed class Booking
{
    public string? BookingDate { get; set; }
    public string? ValueDate { get; set; }
    public string? Purpose { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EUR";
}
