using front.Models;

namespace front;

public sealed class AppointmentPdfService
{
    public async Task<string> ExportAsync(AppointmentView appointment, string patientName)
    {
        var directory = Path.Combine(FileSystem.CacheDirectory, "appointment-pdf");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"appointment-{appointment.Id}-{Guid.NewGuid():N}.pdf");
        try
        {
            await Task.Run(() => AppointmentPdfWriter.Write(path, appointment, patientName));
            return path;
        }
        catch
        {
            if (File.Exists(path)) File.Delete(path);
            throw;
        }
    }
}
