public interface INoteEventHandler<in TEvent>
{
    Task HandleAsync(TEvent @event);
}

