using Microsoft.EntityFrameworkCore;
using NeverMind.Api.Account;
using NeverMind.Api.Modules;
using NeverMind.Data;
using NeverMind.Data.Kanban;

namespace NeverMind.Api.Kanban;

public sealed record BoardRequest(string? Name, string? Icon);

public sealed record BoardSummaryDto(Guid Id, string Name, string Icon, int OpenTasks);

public sealed record BoardDto(Guid Id, string Name, string Icon, List<ColumnDto> Columns);

public sealed record ColumnDto(Guid Id, string Name, bool IsDoneColumn, List<TaskDto> Tasks);

public sealed record TaskDto(Guid Id, Guid ColumnId, string Title, string? Note, DateOnly? DueDate, TimeOnly? DueTime, TaskPriority Priority, TaskColor Color, bool Done);

public sealed record ColumnRequest(string? Name);

public sealed record NewTaskRequest(Guid ColumnId, string? Title);

public sealed record TaskRequest(string? Title, string? Note, DateOnly? DueDate, TimeOnly? DueTime, TaskPriority Priority, TaskColor Color = TaskColor.None);

/// <param name="Index">Place among the other tasks of the target column.</param>
public sealed record MoveTaskRequest(Guid ColumnId, int Index);

public sealed record TaskFilter(string? Search, DateOnly? DueUntil, bool IncludeDone, int Limit);

/// <summary>A task found across boards, with the names of its board and column.</summary>
public sealed record FoundTaskDto(Guid Id, string Title, Guid BoardId, string Board, string Column, DateOnly? DueDate, TimeOnly? DueTime, TaskPriority Priority, TaskColor Color, bool Done);

/// <summary>
/// Boards of the signed-in user. Shared by the web app (KanbanModule) and AI assistants (KanbanTools).
/// Refusals are ModuleExceptions; other people's data is "not found".
/// </summary>
public sealed class KanbanService(CurrentUser me, AppDbContext db)
{
    public const int MaxColumns = 12;
    private const int MaxTasksInColumn = 500;

    public static readonly IReadOnlySet<string> Icons = new HashSet<string> { "folder", "home", "hammer", "briefcase", "cart", "heart", "star", "car" };

    public Task<List<BoardSummaryDto>> ListBoardsAsync(CancellationToken ct)
    {
        var userId = me.Id;
        return db.Set<Board>().Where(b => b.UserId == userId).OrderBy(b => b.CreatedAtUtc)
            .Select(b => new BoardSummaryDto(b.Id, b.Name, b.Icon, b.Columns.SelectMany(c => c.Tasks).Count(t => t.DoneAtUtc == null)))
            .ToListAsync(ct);
    }

    public async Task<BoardDto> GetBoardAsync(Guid id, CancellationToken ct) => ToDto(await FindBoardAsync(id, ct));

    /// <param name="columns">Names of the columns before "Done", which is always added; null = "To do" and "In progress".</param>
    public async Task<BoardDto> CreateBoardAsync(BoardRequest request, IReadOnlyList<string>? columns, CancellationToken ct)
    {
        var name = Name(request.Name);
        var names = columns is { Count: > 0 } ? columns.Select(Name).ToList() : [L.T("Do zrobienia", "To do"), L.T("W trakcie", "In progress")];
        if (names.Count >= MaxColumns) throw TooMany();
        var userId = me.Id;
        if (await db.Set<Board>().CountAsync(b => b.UserId == userId, ct) >= 50) throw TooMany();

        var board = new Board
        {
            Id = Guid.NewGuid(), UserId = userId, Name = name, Icon = Icon(request.Icon), CreatedAtUtc = DateTime.UtcNow,
            Columns =
            [
                .. names.Select((n, i) => new BoardColumn { Id = Guid.NewGuid(), Name = n, Position = i }),
                new BoardColumn { Id = Guid.NewGuid(), Name = L.T("Zrobione", "Done"), Position = names.Count, IsDoneColumn = true },
            ],
        };
        db.Add(board);
        await db.SaveChangesAsync(ct);
        return ToDto(board);
    }

    public async Task<BoardDto> UpdateBoardAsync(Guid id, BoardRequest request, CancellationToken ct)
    {
        var name = Name(request.Name);
        var board = await FindBoardAsync(id, ct);
        board.Name = name;
        board.Icon = Icon(request.Icon);
        await db.SaveChangesAsync(ct);
        return ToDto(board);
    }

    public async Task DeleteBoardAsync(Guid id, CancellationToken ct)
    {
        var userId = me.Id;
        if (await db.Set<Board>().Where(b => b.Id == id && b.UserId == userId).ExecuteDeleteAsync(ct) == 0) throw ModuleException.NotFound();
    }

    public async Task<BoardDto> AddColumnAsync(Guid boardId, string? name, CancellationToken ct)
    {
        var column = new BoardColumn { Id = Guid.NewGuid(), BoardId = boardId, Name = Name(name) };
        var board = await FindBoardAsync(boardId, ct);
        if (board.Columns.Count >= MaxColumns) throw TooMany();

        // New columns go before "Done", which stays last.
        var columns = board.Columns.OrderBy(c => c.Position).ToList();
        columns.Insert(columns.Count > 0 && columns[^1].IsDoneColumn ? columns.Count - 1 : columns.Count, column);
        for (var i = 0; i < columns.Count; i++) columns[i].Position = i;
        db.Add(column);
        await db.SaveChangesAsync(ct);
        return ToDto(board);
    }

    public async Task RenameColumnAsync(Guid id, string? name, CancellationToken ct)
    {
        var valid = Name(name);
        (await FindColumnAsync(id, ct)).Name = valid;
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteColumnAsync(Guid id, CancellationToken ct)
    {
        var column = await FindColumnAsync(id, ct);
        if (column.Tasks.Count > 0)
            throw new ModuleException(L.T("Najpierw przenieś lub usuń zadania z tej kolumny.", "Move or delete the tasks of this column first."), "not_empty");
        db.Remove(column);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Overdue and nearest first, tasks without a date last.</summary>
    public Task<List<FoundTaskDto>> FindTasksAsync(TaskFilter filter, CancellationToken ct)
    {
        var userId = me.Id;
        var tasks = db.Set<BoardTask>().Where(t => t.Column.Board.UserId == userId);
        if (!filter.IncludeDone) tasks = tasks.Where(t => t.DoneAtUtc == null);
        if (filter.DueUntil is { } until) tasks = tasks.Where(t => t.DueDate <= until);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            // Lower case on both sides: PostgreSQL compares case-sensitively, SQL Server usually not.
            var text = filter.Search.Trim().ToLowerInvariant();
            tasks = tasks.Where(t => t.Title.ToLower().Contains(text) || (t.Note != null && t.Note.ToLower().Contains(text)));
        }
        return tasks.OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate).ThenBy(t => t.CreatedAtUtc).Take(Math.Clamp(filter.Limit, 1, 200))
            .Select(t => new FoundTaskDto(t.Id, t.Title, t.Column.BoardId, t.Column.Board.Name, t.Column.Name, t.DueDate, t.DueTime, t.Priority, t.Color, t.DoneAtUtc != null))
            .ToListAsync(ct);
    }

    public async Task<TaskDto> GetTaskAsync(Guid id, CancellationToken ct) => ToDto(await FindTaskAsync(id, ct));

    /// <summary>Adds the tasks at the end of the column: all of them or, when one is invalid, none.</summary>
    public async Task<List<TaskDto>> AddTasksAsync(Guid columnId, IReadOnlyList<TaskRequest> requests, CancellationToken ct)
    {
        var column = await FindColumnAsync(columnId, ct);
        if (column.Tasks.Count + requests.Count > MaxTasksInColumn) throw TooMany();
        var now = DateTime.UtcNow;
        var position = column.Tasks.Count == 0 ? 0 : column.Tasks.Max(t => t.Position) + 1;
        var tasks = new List<BoardTask>();
        foreach (var request in requests)
        {
            var task = new BoardTask { Id = Guid.NewGuid(), ColumnId = column.Id, CreatedAtUtc = now, Position = position++, DoneAtUtc = column.IsDoneColumn ? now : null };
            Apply(request, task);
            tasks.Add(task);
        }
        db.AddRange(tasks);
        await db.SaveChangesAsync(ct);
        return tasks.Select(ToDto).ToList();
    }

    public async Task<TaskDto> UpdateTaskAsync(Guid id, TaskRequest request, CancellationToken ct)
    {
        var task = await FindTaskAsync(id, ct);
        Apply(request, task);
        await db.SaveChangesAsync(ct);
        return ToDto(task);
    }

    public async Task DeleteTaskAsync(Guid id, CancellationToken ct)
    {
        db.Remove(await FindTaskAsync(id, ct));
        await db.SaveChangesAsync(ct);
    }

    public async Task MoveTaskAsync(Guid id, Guid columnId, int index, CancellationToken ct)
    {
        var task = await FindTaskAsync(id, ct);
        var board = await FindBoardAsync(task.Column.BoardId, ct);
        Move(task, board.Columns.SingleOrDefault(c => c.Id == columnId) ?? throw ModuleException.NotFound(), index);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Ticking off moves the task to the "done" column; undoing brings it back to the first one.</summary>
    public async Task SetDoneAsync(Guid id, bool done, CancellationToken ct)
    {
        var task = await FindTaskAsync(id, ct);
        if (task.DoneAtUtc is not null == done) return;

        var board = await FindBoardAsync(task.Column.BoardId, ct);
        task.DoneAtUtc = done ? DateTime.UtcNow : null;
        if (task.Column.IsDoneColumn != done
            && board.Columns.OrderBy(c => c.Position).FirstOrDefault(c => c.IsDoneColumn == done) is { } target)
        {
            Move(task, target, int.MaxValue);
        }
        await db.SaveChangesAsync(ct);
    }

    private static void Move(BoardTask task, BoardColumn target, int index)
    {
        // Leaving the done column reopens the task; other moves keep its state.
        if (target.IsDoneColumn) task.DoneAtUtc ??= DateTime.UtcNow;
        else if (task.Column.IsDoneColumn) task.DoneAtUtc = null;

        var tasks = target.Tasks.Where(t => t.Id != task.Id).OrderBy(t => t.Position).ToList();
        tasks.Insert(Math.Clamp(index, 0, tasks.Count), task);
        for (var i = 0; i < tasks.Count; i++) tasks[i].Position = i;
        task.ColumnId = target.Id;
    }

    private static void Apply(TaskRequest request, BoardTask task)
    {
        if (request.Title?.Trim().Length is not (>= 1 and <= 200)) throw new ModuleException(L.T("Podaj tytuł (do 200 znaków).", "Enter a title (up to 200 characters)."));
        if (request.Note?.Length > 4000) throw new ModuleException(L.T("Notatka może mieć do 4000 znaków.", "A note can have up to 4000 characters."));
        if (!Enum.IsDefined(request.Priority)) throw new ModuleException(L.T("Nieznany priorytet.", "Unknown priority."));
        if (!Enum.IsDefined(request.Color)) throw new ModuleException(L.T("Nieznany kolor.", "Unknown colour."));
        task.Title = request.Title.Trim();
        task.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        task.DueDate = request.DueDate;
        task.DueTime = request.DueDate is null ? null : request.DueTime;
        task.Priority = request.Priority;
        task.Color = request.Color;
    }

    private async Task<Board> FindBoardAsync(Guid id, CancellationToken ct)
    {
        var userId = me.Id;
        return await db.Set<Board>().Include(b => b.Columns).ThenInclude(c => c.Tasks).AsSplitQuery()
            .SingleOrDefaultAsync(b => b.Id == id && b.UserId == userId, ct) ?? throw ModuleException.NotFound();
    }

    private async Task<BoardColumn> FindColumnAsync(Guid id, CancellationToken ct)
    {
        var userId = me.Id;
        return await db.Set<BoardColumn>().Include(c => c.Tasks)
            .SingleOrDefaultAsync(c => c.Id == id && c.Board.UserId == userId, ct) ?? throw ModuleException.NotFound();
    }

    private async Task<BoardTask> FindTaskAsync(Guid id, CancellationToken ct)
    {
        var userId = me.Id;
        return await db.Set<BoardTask>().Include(t => t.Column)
            .SingleOrDefaultAsync(t => t.Id == id && t.Column.Board.UserId == userId, ct) ?? throw ModuleException.NotFound();
    }

    private static BoardDto ToDto(Board b) => new(b.Id, b.Name, b.Icon, b.Columns.OrderBy(c => c.Position)
        .Select(c => new ColumnDto(c.Id, c.Name, c.IsDoneColumn, c.Tasks.OrderBy(t => t.Position).Select(ToDto).ToList())).ToList());

    private static TaskDto ToDto(BoardTask t) => new(t.Id, t.ColumnId, t.Title, t.Note, t.DueDate, t.DueTime, t.Priority, t.Color, t.DoneAtUtc is not null);

    private static string Icon(string? icon) => icon is not null && Icons.Contains(icon) ? icon : "folder";

    private static string Name(string? name) => name?.Trim() is { Length: >= 1 and <= 100 } valid
        ? valid
        : throw new ModuleException(L.T("Podaj nazwę (do 100 znaków).", "Enter a name (up to 100 characters)."));

    private static ModuleException TooMany() => new(L.T("Osiągnięto limit. Usuń coś, aby dodać nowe.", "Limit reached. Delete something first."), "too_many");
}
