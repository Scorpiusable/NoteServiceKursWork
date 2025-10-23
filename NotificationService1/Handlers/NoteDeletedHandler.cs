public class NoteDeletedHandler : INoteEventHandler<NoteDeletedEvent>
{
    private readonly ILogger<NoteDeletedHandler> _logger;

    public NoteDeletedHandler(ILogger<NoteDeletedHandler> logger)
    {
        _logger = logger;
    }

    public Task HandleAsync(NoteDeletedEvent @event)
    {    
        _logger.LogInformation(
            "[DELETED] DeletedAt={DeletedAt} | ID={Id} | Title={Title}",
            @event.DeletedAt,
            @event.Id,
            @event.Title
        ); 
        return Task.CompletedTask;
    }
}