using System.Text.Json.Serialization;

namespace AssistantWebApi.Database.Entity;

public class AssistantSubject
{
    public long Id { get; set; }
    public long AssistantId { get; set; }
    public int Subject { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    [JsonIgnore]
    public AssistantAccount Assistant { get; set; } = null!;
}
