using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Emby.Plugin.MetaShark.Model;

public class DoubanSuggestResult
{
    [JsonPropertyName("cards")]
    public List<DoubanSuggest>? Cards { get; set; }
}
