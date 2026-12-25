using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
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
                var text = page.GetText();
                Dispatcher.Invoke(() => OcrText.Text = text);
            });
            PageInfo.Text = "OCR abgeschlossen. Text bitte prüfen.";
            StatusText.Text = "OCR abgeschlossen. Die Buchungserkennung ist noch eine frühe Basis und muss je Banklayout geprüft werden.";
            ParseBookings(OcrText.Text);
        }
        catch (Exception ex)
        {
            StatusText.Text = "OCR konnte nicht abgeschlossen werden.";
            MessageBox.Show(ex.Message, "OCR-Fehler", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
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
        var dialog = new SaveFileDialog { Filter = "CSV-Datei|*.csv", FileName = "Buchungen.csv" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("Buchungsdatum;Wertstellung;Buchungstext;Betrag;Währung");
            foreach (var b in _bookings)
            {
                static string Escape(string? value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
                sb.Append(Escape(b.BookingDate)).Append(';')
                  .Append(Escape(b.ValueDate)).Append(';')
                  .Append(Escape(b.Purpose)).Append(';')
                  .Append(b.Amount.ToString(CultureInfo.InvariantCulture)).Append(';')
                  .AppendLine(Escape(b.Currency));
            }
            File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
            StatusText.Text = $"CSV exportiert: {dialog.FileName}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Exportfehler", MessageBoxButton.OK, MessageBoxImage.Error);
        }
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
