using System.Text.Json.Serialization;

namespace Emby.Plugin.DoubanPlugin.Model;

public class ApiResult
{
    [JsonPropertyName("code")]
    public int Code { get; set; }
    [JsonPropertyName("msg")]
    public string Msg { get; set; } = string.Empty;

    public ApiResult(int code, string msg = "")
    {
        this.Code = code;
        this.Msg = msg;
    }
}