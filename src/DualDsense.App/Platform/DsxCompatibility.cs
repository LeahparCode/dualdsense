namespace DualDsense.App.Platform;

/// <summary>
/// Mods feitos para o DualSenseX/DSX procuram a porta UDP em C:\Temp\DualSenseX\DualSenseX_PortNumber.txt.
/// Gravamos esse arquivo (opcional) para que eles encontrem o DualDsense sem nenhuma mudança.
/// </summary>
public static class DsxCompatibility
{
    public static string Directory => Path.Combine(Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\", "Temp", "DualSenseX");

    public static string PortFile => Path.Combine(Directory, "DualSenseX_PortNumber.txt");

    public static bool WritePort(int port)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(PortFile, port.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
