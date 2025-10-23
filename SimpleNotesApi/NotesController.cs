using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using System.Text.Json;
using RabbitMQ.Client;
using System.Text;

[ApiController]
[Route("notes")]
public class NotesController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IConnectionMultiplexer _connectionMultiplexer;
    private readonly IConnection _rabbitConnection;

    public NotesController(AppDbContext context,
           IConnectionMultiplexer connectionMultiplexer,
           IConnection rabbitConnection)
    {
        _context = context;
        _connectionMultiplexer = connectionMultiplexer;
        _rabbitConnection = rabbitConnection;
    }

    [HttpGet]
    public async Task<ActionResult<List<Note>>> GetNotes()
    {
        var redis = _connectionMultiplexer.GetDatabase();
        const string cacheKey = "notes:list";
        var ttl = TimeSpan.FromMinutes(5);

        var cached = await redis.StringGetAsync(cacheKey);
        if (!cached.IsNullOrEmpty)
        {
            await redis.KeyExpireAsync(cacheKey, ttl);

            var notes = JsonSerializer.Deserialize<List<Note>>(cached!);
            return notes;
        }

        var notesFromDb = await _context.Notes.ToListAsync();
        await redis.StringSetAsync(cacheKey, JsonSerializer.Serialize(notesFromDb), ttl);
        return notesFromDb;
    }
    


    [HttpGet("{id}")]
    public async Task<ActionResult<Note>> GetNoteById(int id)
    {
        var redis = _connectionMultiplexer.GetDatabase();
        var cacheKey = $"note:{id}";
        var ttl = TimeSpan.FromMinutes(5);

        var cached = await redis.StringGetAsync(cacheKey);
        if (!cached.IsNullOrEmpty)
        {
            await redis.KeyExpireAsync(cacheKey, ttl);
            var cachedNote = JsonSerializer.Deserialize<Note>(cached!);
            return cachedNote;
        }

        var noteFromDb = await _context.Notes.FindAsync(id);
        if (noteFromDb == null) return NotFound();

        await redis.StringSetAsync(cacheKey, JsonSerializer.Serialize(noteFromDb), ttl);
        return noteFromDb;
    }
    



    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteNote(int id)
    {
        var note = await _context.Notes.FindAsync(id);
        if (note == null) return NotFound();

        _context.Notes.Remove(note);
        await _context.SaveChangesAsync();


        await PublishEventAsync(new
        {
            EventType = "NoteDeleted",
            Id = note.Id,
            Title = note.Title,
            DeletedAt = DateTime.UtcNow
        });


        var redis = _connectionMultiplexer.GetDatabase();
        await redis.KeyDeleteAsync($"note:{id}");
        await redis.KeyDeleteAsync("notes:list"); 

        return NoContent();
    }


    [HttpPost]
    public async Task<ActionResult<Note>> CreateNote([FromBody] CreateNoteDto noteDto)
    {
        if (string.IsNullOrWhiteSpace(noteDto.Title))
            return BadRequest("Title is required.");

        var newNote = new Note
        {
            Title = noteDto.Title,
            Content = noteDto.Content ?? string.Empty,
            CreatedAt = DateTime.UtcNow
        };

        _context.Notes.Add(newNote);
        await _context.SaveChangesAsync();

        // Инвалидация кеша списка
        var redis = _connectionMultiplexer.GetDatabase();
        await redis.KeyDeleteAsync("notes:list");

        await PublishEventAsync(new
        {
            EventType = "NoteCreated",
            Id = newNote.Id,
            Title = newNote.Title,
            CreatedAt = newNote.CreatedAt
        });

        return CreatedAtAction(nameof(GetNoteById), new { id = newNote.Id }, newNote);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateNote(int id, [FromBody] UpdateNoteDto updateDto)
    {
        var existingNote = await _context.Notes.FindAsync(id);
        if (existingNote == null)
            return NotFound();

        if (!string.IsNullOrWhiteSpace(updateDto.Title))
            existingNote.Title = updateDto.Title;
        if (updateDto.Content != null)
            existingNote.Content = updateDto.Content;
        
        await PublishEventAsync(new
        {
            EventType = "NoteUpdated",
            Id = existingNote.Id,
            Title = existingNote.Title,
            UpdatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();

        // Инвалидация кеша: и по ID, и списка
        var redis = _connectionMultiplexer.GetDatabase();
        await redis.KeyDeleteAsync($"note:{id}");
        await redis.KeyDeleteAsync("notes:list");

        return NoContent();
    }


    private async Task PublishEventAsync(object eventData)
    {
        var channel = await _rabbitConnection.CreateChannelAsync();
        try
        {
            await channel.ExchangeDeclareAsync("notes", ExchangeType.Fanout, durable: true);
            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(eventData));
            await channel.BasicPublishAsync("notes", routingKey: "", body: body);
        }
        finally
        {
            await channel.DisposeAsync();
        }
    }

    
}