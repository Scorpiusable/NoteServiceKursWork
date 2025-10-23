using Microsoft.EntityFrameworkCore;

public class AppDbContext : DbContext
{
    public DbSet<Note> Notes { get; set; } = null!;

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new NoteConfiguration());
    }
}