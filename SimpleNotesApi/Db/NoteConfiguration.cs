using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class NoteConfiguration : IEntityTypeConfiguration<Note>
{
    public void Configure(EntityTypeBuilder<Note> builder)
    {
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Title)
               .IsRequired()
               .HasMaxLength(256);

        builder.Property(d => d.Content).IsRequired();
        
        builder.Property(d => d.CreatedAt)               
               .HasDefaultValueSql("NOW()");        
    }
}