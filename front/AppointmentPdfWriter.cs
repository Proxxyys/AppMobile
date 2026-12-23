using System.Globalization;
using front.Models;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace front;

public static class AppointmentPdfWriter
{
    private static readonly object FontLock = new();
    private static bool _fontsReady;

    public static void Write(string path, AppointmentView appointment, string patientName)
    {
        lock (FontLock)
        {
            if (!_fontsReady)
            {
                GlobalFontSettings.FontResolver = new EmbeddedFontResolver();
                _fontsReady = true;
            }
        }
        using var document = new PdfDocument();
        document.Info.Title = $"Запись на приём №{appointment.Id}";
        document.Info.Creator = "MedApp";
        var regular = new XFont("MedApp", 11, XFontStyleEx.Regular);
        var bold = new XFont("MedApp", 11, XFontStyleEx.Bold);
        var title = new XFont("MedApp", 20, XFontStyleEx.Bold);
        var small = new XFont("MedApp", 9, XFontStyleEx.Regular);
        XGraphics? graphics = null;
        const double margin = 48;
        const double width = 499;
        double y = 0;
        var pageNumber = 0;

        void NewPage()
        {
            graphics?.Dispose();
            var page = document.AddPage();
            page.Size = PdfSharp.PageSize.A4;
            graphics = XGraphics.FromPdfPage(page);
            pageNumber++;
            graphics.DrawString("MedApp • Информация о записи", small, XBrushes.Gray,
                new XRect(margin, 25, width, 14), XStringFormats.TopLeft);
            graphics.DrawString($"Страница {pageNumber}", small, XBrushes.Gray,
                new XRect(margin, 804, width, 14), XStringFormats.TopLeft);
            y = 60;
        }

        void Line(string value, XFont font, double height = 17)
        {
            if (y + height > 780) NewPage();
            graphics!.DrawString(value, font, XBrushes.Black,
                new XRect(margin, y, width, height), XStringFormats.TopLeft);
            y += height;
        }

        void Text(string? text, XFont font)
        {
            var normalized = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Replace('\t', ' ');
            normalized = new string(normalized.Where(c => c == '\n' || !char.IsControl(c)).ToArray());
            if (string.IsNullOrWhiteSpace(normalized)) normalized = "Не указано";
            foreach (var paragraph in normalized.Split('\n'))
            {
                if (paragraph.Length == 0) { Line("", font); continue; }
                var current = "";
                foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var candidate = current.Length == 0 ? word : current + " " + word;
                    if (graphics!.MeasureString(candidate, font).Width <= width)
                    { current = candidate; continue; }
                    if (current.Length > 0) { Line(current, font); current = ""; }
                    var elements = StringInfo.GetTextElementEnumerator(word);
                    while (elements.MoveNext())
                    {
                        var element = elements.GetTextElement();
                        if (current.Length > 0 && graphics.MeasureString(current + element, font).Width > width)
                        { Line(current, font); current = ""; }
                        current += element;
                    }
                }
                if (current.Length > 0) Line(current, font);
            }
        }

        void Field(string label, string? value)
        {
            if (y + 42 > 780) NewPage();
            Text(label, bold);
            Text(value, regular);
            y += 10;
        }

        try
        {
            NewPage();
            Line($"Запись на приём №{appointment.Id}", title, 34);
            y += 12;
            Field("Пациент", patientName);
            Field("Врач", appointment.DoctorName);
            Field("Специальность", appointment.Specialty);
            Field("Поликлиника", appointment.ClinicName);
            Field("Адрес", appointment.ClinicAddress);
            Field("Дата и время", $"{appointment.Date:dd.MM.yyyy}, {appointment.Time:hh\\:mm}");
            Field("Статус", appointment.Status);
            Field("Жалобы / комментарий", appointment.Complaint);
            y += 10;
            graphics!.Dispose();
            graphics = null;
            document.Save(path);
        }
        finally { graphics?.Dispose(); }
    }

    private sealed class EmbeddedFontResolver : IFontResolver
    {
        public string DefaultFontName => "MedApp";
        public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
            new(isBold ? "MedApp.Bold" : "MedApp.Regular");

        public byte[] GetFont(string faceName)
        {
            var resource = faceName == "MedApp.Bold" ? "front.PdfFonts.Bold" : "front.PdfFonts.Regular";
            using var stream = typeof(AppointmentPdfWriter).Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException("Не найден встроенный шрифт PDF.");
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
}
