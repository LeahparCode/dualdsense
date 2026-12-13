namespace DualDsense.App.Platform;

/// <summary>
/// Muitos mods de gatilhos adaptativos procuram a porta UDP num arquivo de texto em C:\Temp. O nome da
/// pasta e do arquivo é o que esses mods esperam e não pode mudar.
/// Gravamos esse arquivo (opcional) para que eles encontrem o DualDsense sem nenhuma mudança.
/// </summary>
public static class ModPortFile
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
