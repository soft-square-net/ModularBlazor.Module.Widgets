using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace soft.square.net.WebApi.Modules.Widgets.Core.Settings;

/// <summary>How a settings version is stored: web JSON (camelCase) without nulls; unknown properties are ignored on read.</summary>
public static class WidgetSettingsJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping // stored, never written into a page
    };

    public static string Write(WidgetSettings settings) => JsonSerializer.Serialize(settings, Options);

    public static WidgetSettings Read(string json) => JsonSerializer.Deserialize<WidgetSettings>(json, Options) ?? new WidgetSettings();
}
