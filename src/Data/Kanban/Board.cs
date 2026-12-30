using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NeverMind.Data.Core;

namespace NeverMind.Data.Kanban;

public enum TaskPriority
{
    Low,
    Normal,
    High,
}

/// <summary>Lets the user group tasks at a glance; the meaning of a colour is up to them.</summary>
public enum TaskColor
{
    None,
    Red,
    Orange,
    Yellow,
    Green,
    Blue,
    Purple,
}

public class Board
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Icon name known to the frontend, e.g. "folder".</summary>
    public string Icon { get; set; } = "folder";

    public DateTime CreatedAtUtc { get; set; }

    public List<BoardColumn> Columns { get; set; } = [];
}

public class BoardColumn
{
    public Guid Id { get; set; }

    public Guid BoardId { get; set; }

    public Board Board { get; set; } = null!;

    public string Name { get; set; } = string.Empty;

    public int Position { get; set; }

    /// <summary>Tasks moved here become done; tasks ticked off elsewhere move here.</summary>
    public bool IsDoneColumn { get; set; }

    public List<BoardTask> Tasks { get; set; } = [];
}

public class BoardTask
{
    public Guid Id { get; set; }

    public Guid ColumnId { get; set; }

    public BoardColumn Column { get; set; } = null!;

    public string Title { get; set; } = string.Empty;

    public string? Note { get; set; }

    public DateOnly? DueDate { get; set; }

    public TimeOnly? DueTime { get; set; }

    public TaskPriority Priority { get; set; } = TaskPriority.Normal;

    public TaskColor Color { get; set; }

    public int Position { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? DoneAtUtc { get; set; }
}

internal sealed class BoardConfiguration : IEntityTypeConfiguration<Board>
{
    public void Configure(EntityTypeBuilder<Board> e)
    {
        e.Property(x => x.Name).HasMaxLength(100).IsRequired();
        e.Property(x => x.Icon).HasMaxLength(30).IsRequired();
        e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BoardColumnConfiguration : IEntityTypeConfiguration<BoardColumn>
{
    public void Configure(EntityTypeBuilder<BoardColumn> e)
    {
        e.Property(x => x.Name).HasMaxLength(100).IsRequired();
        e.HasOne(x => x.Board).WithMany(b => b.Columns).HasForeignKey(x => x.BoardId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BoardTaskConfiguration : IEntityTypeConfiguration<BoardTask>
{
    public void Configure(EntityTypeBuilder<BoardTask> e)
    {
        e.Property(x => x.Title).HasMaxLength(200).IsRequired();
        e.Property(x => x.Note).HasMaxLength(4000);
        e.HasOne(x => x.Column).WithMany(c => c.Tasks).HasForeignKey(x => x.ColumnId).OnDelete(DeleteBehavior.Cascade);
    }
}
