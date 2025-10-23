
public class NoteDeletedEvent
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime DeletedAt { get; set; }
}