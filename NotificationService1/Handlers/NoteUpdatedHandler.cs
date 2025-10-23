public class NoteUpdatedHandler : INoteEventHandler<NoteUpdatedEvent>
{
    private readonly ILogger<NoteUpdatedHandler> _logger;

    public NoteUpdatedHandler(ILogger<NoteUpdatedHandler> logger)
    {
        _logger = logger;
    }

    public Task HandleAsync(NoteUpdatedEvent @event)
    {        
        _logger.LogInformation(
            "[UPDATED] UpdatedAt={UpdatedAt} | ID={Id} | Title={Title}",
            @event.UpdatedAt,
            @event.Id,
            @event.Title
        ); 
        return Task.CompletedTask;
    }
}