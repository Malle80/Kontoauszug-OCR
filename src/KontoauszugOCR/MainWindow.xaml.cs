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
        // Conservative starter parser: extracts lines with a German amount at the end.
        var amountPattern = new Regex(@"(?<amount>-?\d{1,3}(?:\.\d{3})*,\d{2})\s*(?:EUR|€)?\s*$");
        foreach (var line in text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
        {
            var match = amountPattern.Match(line.Trim());
            if (!match.Success) continue;
            var raw = match.Groups["amount"].Value;
            if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.GetCultureInfo("de-DE"), out var amount)) continue;
            var description = line[..match.Index].Trim();
            _bookings.Add(new Booking { Purpose = description, Amount = amount, Currency = "EUR" });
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
