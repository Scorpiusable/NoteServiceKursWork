public class NoteCreatedHandler : INoteEventHandler<NoteCreatedEvent>
{
    private readonly ILogger<NoteCreatedHandler> _logger;

    public NoteCreatedHandler(ILogger<NoteCreatedHandler> logger)
    {
        _logger = logger;
    }

    public Task HandleAsync(NoteCreatedEvent @event)
    {
        _logger.LogInformation(
            "[CREATED] CreatedAt={CreatedAt} | ID={Id} | Title={Title}",
            @event.CreatedAt,
            @event.Id,
            @event.Title
        );     

        return Task.CompletedTask;
    }
}