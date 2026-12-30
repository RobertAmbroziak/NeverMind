using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NeverMind.Api.Configuration;
using NeverMind.Api.Mcp;
using NeverMind.Api.Modules;
using NeverMind.Data.Kanban;

namespace NeverMind.Api.Kanban;

public sealed record McpTaskInput(
    [property: Description("Short title, up to 200 characters.")] string Title,
    [property: Description("Optional details, plain text, up to 4000 characters.")] string? Note = null,
    [property: Description("Optional due date, yyyy-MM-dd.")] string? DueDate = null,
    [property: Description("Optional due time, HH:mm; needs dueDate.")] string? DueTime = null,
    [property: Description("low, normal (default) or high.")] string? Priority = null,
    [property: Description("Optional colour for grouping: none, red, orange, yellow, green, blue or purple.")] string? Color = null);

/// <summary>Kanban tools for AI assistants. Dates are strings, so a wrong one gets a clear answer instead of a protocol error.</summary>
[McpServerToolType]
public sealed class KanbanTools(McpToolRunner run, KanbanService kanban, IOptions<AppUrlOptions> urls)
{
    public const string Instructions =
        "Tasks live on Kanban boards: board > columns > tasks. The column with isDoneColumn=true holds finished tasks. " +
        "Before adding tasks find the board with list_boards; when no board fits, ask whether to create one. " +
        "Create a board with create_board, then add all its tasks with a single create_tasks call. " +
        "When the user asks for a plan, propose the list of tasks first and save it after they agree; save directly when they dictate concrete tasks. " +
        "After saving give a short summary and the board url.";

    [McpServerTool(Name = "list_boards", ReadOnly = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.ReadSecurity),
     Description("List the user's boards with the number of open tasks.")]
    public Task<CallToolResult> ListBoards(CancellationToken ct) => run.ReadAsync(async () => await kanban.ListBoardsAsync(ct), ct);

    [McpServerTool(Name = "get_board", ReadOnly = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.ReadSecurity),
     Description("Read one board with its columns and all tasks, in display order.")]
    public Task<CallToolResult> GetBoard(Guid boardId, CancellationToken ct) => run.ReadAsync(async () => WithUrl(await kanban.GetBoardAsync(boardId, ct)), ct);

    [McpServerTool(Name = "find_tasks", ReadOnly = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.ReadSecurity),
     Description("Find tasks on all boards, nearest due date first. Use dueUntil=today for 'what do I have today' (it includes overdue tasks).")]
    public Task<CallToolResult> FindTasks(
        [Description("Text to find in the title or note.")] string? search = null,
        [Description("Only tasks due on or before this day, yyyy-MM-dd.")] string? dueUntil = null,
        [Description("Include finished tasks.")] bool includeDone = false,
        [Description("Maximum number of tasks, 1-200.")] int limit = 50,
        CancellationToken ct = default) =>
        run.ReadAsync(async () => await kanban.FindTasksAsync(new TaskFilter(search, Date(dueUntil), includeDone, limit), ct), ct);

    [McpServerTool(Name = "create_board", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.WriteSecurity),
     Description("Create a board. By default it gets the columns 'To do', 'In progress' and 'Done' in the user's language. Returns the board with column ids.")]
    public Task<CallToolResult> CreateBoard(
        Guid operationId,
        string name,
        [Description("folder (default), home, hammer, briefcase, cart, heart, star or car.")] string? icon = null,
        [Description("Only when the user wants other columns: their names in order, WITHOUT the final 'Done' column, which is always added.")] string[]? columns = null,
        CancellationToken ct = default) =>
        run.WriteAsync(operationId, "create_board", new { name, icon, columns },
            async () => WithUrl(await kanban.CreateBoardAsync(new BoardRequest(name, icon), columns, ct)), ct);

    [McpServerTool(Name = "update_board", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.WriteSecurity),
     Description("Rename a board or change its icon. Omitted values stay unchanged.")]
    public Task<CallToolResult> UpdateBoard(Guid operationId, Guid boardId, string? name = null, string? icon = null, CancellationToken ct = default) =>
        run.WriteAsync(operationId, "update_board", new { boardId, name, icon }, async () =>
        {
            var board = await kanban.GetBoardAsync(boardId, ct);
            return WithUrl(await kanban.UpdateBoardAsync(boardId, new BoardRequest(name ?? board.Name, icon ?? board.Icon), ct));
        }, ct);

    [McpServerTool(Name = "delete_board", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.WriteSecurity),
     Description("Permanently delete a board with all its columns and tasks. Always confirm first, naming the board and the number of tasks.")]
    public Task<CallToolResult> DeleteBoard(Guid operationId, Guid boardId, CancellationToken ct) =>
        run.WriteAsync(operationId, "delete_board", new { boardId }, () => Done(kanban.DeleteBoardAsync(boardId, ct)), ct);

    [McpServerTool(Name = "add_column", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.WriteSecurity),
     Description("Add a column to a board, before the 'Done' column.")]
    public Task<CallToolResult> AddColumn(Guid operationId, Guid boardId, string name, CancellationToken ct) =>
        run.WriteAsync(operationId, "add_column", new { boardId, name }, async () => WithUrl(await kanban.AddColumnAsync(boardId, name, ct)), ct);

    [McpServerTool(Name = "rename_column", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.WriteSecurity),
     Description("Rename a column.")]
    public Task<CallToolResult> RenameColumn(Guid operationId, Guid columnId, string name, CancellationToken ct) =>
        run.WriteAsync(operationId, "rename_column", new { columnId, name }, () => Done(kanban.RenameColumnAsync(columnId, name, ct)), ct);

    [McpServerTool(Name = "delete_column", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.WriteSecurity),
     Description("Delete an empty column. A column with tasks is refused: move or delete them first.")]
    public Task<CallToolResult> DeleteColumn(Guid operationId, Guid columnId, CancellationToken ct) =>
        run.WriteAsync(operationId, "delete_column", new { columnId }, () => Done(kanban.DeleteColumnAsync(columnId, ct)), ct);

    [McpServerTool(Name = "create_tasks", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.WriteSecurity),
     Description("Add 1-50 tasks to a board in one call, in the given order. When one task is invalid nothing is saved.")]
    public Task<CallToolResult> CreateTasks(
        Guid operationId,
        Guid boardId,
        McpTaskInput[] tasks,
        [Description("Column of this board; omit for the first one.")] Guid? columnId = null,
        CancellationToken ct = default) =>
        run.WriteAsync(operationId, "create_tasks", new { boardId, columnId, tasks }, async () =>
        {
            if (tasks.Length is < 1 or > 50) throw new ModuleException(L.T("Podaj od 1 do 50 zadań.", "Give 1 to 50 tasks."));
            var requests = tasks.Select(t => new TaskRequest(t.Title, t.Note, Date(t.DueDate), Time(t.DueTime, t.DueDate is not null), Priority(t.Priority) ?? TaskPriority.Normal, Color(t.Color) ?? TaskColor.None)).ToList();
            var board = await kanban.GetBoardAsync(boardId, ct);
            var column = columnId is null ? board.Columns.FirstOrDefault() : board.Columns.SingleOrDefault(c => c.Id == columnId);
            if (column is null) throw ModuleException.NotFound();
            return new { url = Url(boardId), column = column.Name, tasks = await kanban.AddTasksAsync(column.Id, requests, ct) };
        }, ct);

    [McpServerTool(Name = "update_task", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.WriteSecurity),
     Description("Change a task. Omitted values stay unchanged; an empty string removes the note, due date (with the time) or due time. Use move_task or set_task_done to change its column or state.")]
    public Task<CallToolResult> UpdateTask(
        Guid operationId,
        Guid taskId,
        string? title = null,
        string? note = null,
        [Description("yyyy-MM-dd, or an empty string to remove it.")] string? dueDate = null,
        [Description("HH:mm, or an empty string to remove it.")] string? dueTime = null,
        [Description("low, normal or high.")] string? priority = null,
        [Description("none, red, orange, yellow, green, blue or purple.")] string? color = null,
        CancellationToken ct = default) =>
        run.WriteAsync(operationId, "update_task", new { taskId, title, note, dueDate, dueTime, priority, color }, async () =>
        {
            var task = await kanban.GetTaskAsync(taskId, ct);
            var date = dueDate is null ? task.DueDate : Date(dueDate);
            return await kanban.UpdateTaskAsync(taskId, new TaskRequest(
                title ?? task.Title,
                note ?? task.Note,
                date,
                dueTime is null ? task.DueTime : Time(dueTime, date is not null),
                Priority(priority) ?? task.Priority,
                Color(color) ?? task.Color), ct);
        }, ct);

    [McpServerTool(Name = "move_task", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.WriteSecurity),
     Description("Move a task to a column of the same board. Moving into the 'Done' column finishes the task, moving out reopens it.")]
    public Task<CallToolResult> MoveTask(
        Guid operationId,
        Guid taskId,
        Guid columnId,
        [Description("Place in the column counted from 0; omit for the end.")] int? index = null,
        CancellationToken ct = default) =>
        run.WriteAsync(operationId, "move_task", new { taskId, columnId, index }, () => Done(kanban.MoveTaskAsync(taskId, columnId, index ?? int.MaxValue, ct)), ct);

    [McpServerTool(Name = "set_task_done", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.WriteSecurity),
     Description("Finish a task (it moves to the 'Done' column) or reopen it with done=false.")]
    public Task<CallToolResult> SetTaskDone(Guid operationId, Guid taskId, bool done = true, CancellationToken ct = default) =>
        run.WriteAsync(operationId, "set_task_done", new { taskId, done }, () => Done(kanban.SetDoneAsync(taskId, done, ct)), ct);

    [McpServerTool(Name = "delete_task", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false), McpMeta("securitySchemes", JsonValue = McpToolRunner.WriteSecurity),
     Description("Permanently delete a task. For finished work use set_task_done instead. Confirm first, naming the task.")]
    public Task<CallToolResult> DeleteTask(Guid operationId, Guid taskId, CancellationToken ct) =>
        run.WriteAsync(operationId, "delete_task", new { taskId }, () => Done(kanban.DeleteTaskAsync(taskId, ct)), ct);

    private string Url(Guid boardId) => $"{urls.Value.FrontendUrl.TrimEnd('/')}/zadania/{boardId}";

    private object WithUrl(BoardDto board) => new { board.Id, board.Name, board.Icon, url = Url(board.Id), board.Columns };

    private static async Task<object> Done(Task work)
    {
        await work;
        return new { ok = true };
    }

    internal static DateOnly? Date(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new ModuleException(L.T($"Nieprawidłowa data „{value}”. Użyj formatu RRRR-MM-DD.", $"Invalid date “{value}”. Use yyyy-MM-dd."));
    }

    internal static TimeOnly? Time(string? value, bool hasDate)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!hasDate) throw new ModuleException(L.T("Godzina wymaga daty.", "A time needs a date."));
        return TimeOnly.TryParseExact(value.Trim(), ["HH:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : throw new ModuleException(L.T($"Nieprawidłowa godzina „{value}”. Użyj formatu GG:MM.", $"Invalid time “{value}”. Use HH:mm."));
    }

    internal static TaskColor? Color(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        null or "" => null,
        "none" => TaskColor.None,
        "red" => TaskColor.Red,
        "orange" => TaskColor.Orange,
        "yellow" => TaskColor.Yellow,
        "green" => TaskColor.Green,
        "blue" => TaskColor.Blue,
        "purple" => TaskColor.Purple,
        _ => throw new ModuleException(L.T("Kolor to none, red, orange, yellow, green, blue albo purple.", "Colour is none, red, orange, yellow, green, blue or purple.")),
    };

    internal static TaskPriority? Priority(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        null or "" => null,
        "low" => TaskPriority.Low,
        "normal" => TaskPriority.Normal,
        "high" => TaskPriority.High,
        _ => throw new ModuleException(L.T("Priorytet to low, normal albo high.", "Priority is low, normal or high.")),
    };
}
