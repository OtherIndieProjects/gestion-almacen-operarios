using System.IO;
using System.Text.Json;

namespace GestionAlmacenOperarios.PC;

public sealed class PuestoSettings
{
    private static readonly string PathName = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GestionAlmacenOperarios",
        "puesto.json");

    public string ScalePort { get; set; } = "";

    public int ScaleBaud { get; set; } = 9600;

    public string LabelPrinter { get; set; } = "";

    public static PuestoSettings Load()
    {
        try
        {
            if (File.Exists(PathName))
            {
                var loaded = JsonSerializer.Deserialize<PuestoSettings>(File.ReadAllText(PathName));
                if (loaded is not null)
                {
                    if (loaded.ScaleBaud is < 300 or > 115200)
                    {
                        loaded.ScaleBaud = 9600;
                    }

                    loaded.ScalePort ??= "";
                    loaded.LabelPrinter ??= "";
                    return loaded;
                }
            }
        }
        catch (IOException)
        {
        }
        catch (JsonException)
        {
        }

        return new PuestoSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        File.WriteAllText(PathName, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
