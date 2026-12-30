using Microsoft.EntityFrameworkCore;
using NeverMind.Api.Modules;
using NeverMind.Data;
using NeverMind.Data.Kanban;

namespace NeverMind.Api.Kanban;

/// <summary>Task boards with columns.</summary>
public sealed class KanbanModule : IAppModule
{
    public string Id => "kanban";

    public void AddServices(IServiceCollection services) => services.AddScoped<KanbanService>();

    public void AddMcpTools(IMcpServerBuilder server) => server.WithTools<KanbanTools>();

    public string McpInstructions => KanbanTools.Instructions;

    public void MapEndpoints(RouteGroupBuilder group)
    {
        group.MapGet("/boards", (KanbanService kanban, CancellationToken ct) => kanban.ListBoardsAsync(ct));
        group.MapPost("/boards", (BoardRequest request, KanbanService kanban, CancellationToken ct) => kanban.CreateBoardAsync(request, null, ct));
        group.MapGet("/boards/{id:guid}", (Guid id, KanbanService kanban, CancellationToken ct) => kanban.GetBoardAsync(id, ct));
        group.MapPut("/boards/{id:guid}", (Guid id, BoardRequest request, KanbanService kanban, CancellationToken ct) => kanban.UpdateBoardAsync(id, request, ct));
        group.MapDelete("/boards/{id:guid}", (Guid id, KanbanService kanban, CancellationToken ct) => NoContent(kanban.DeleteBoardAsync(id, ct)));

        group.MapPost("/boards/{id:guid}/columns", (Guid id, ColumnRequest request, KanbanService kanban, CancellationToken ct) => kanban.AddColumnAsync(id, request.Name, ct));
        group.MapPut("/columns/{id:guid}", (Guid id, ColumnRequest request, KanbanService kanban, CancellationToken ct) => NoContent(kanban.RenameColumnAsync(id, request.Name, ct)));
        group.MapDelete("/columns/{id:guid}", (Guid id, KanbanService kanban, CancellationToken ct) => NoContent(kanban.DeleteColumnAsync(id, ct)));

        group.MapPost("/tasks", async (NewTaskRequest request, KanbanService kanban, CancellationToken ct) =>
            (await kanban.AddTasksAsync(request.ColumnId, [new TaskRequest(request.Title, null, null, null, TaskPriority.Normal)], ct))[0]);
        group.MapPut("/tasks/{id:guid}", (Guid id, TaskRequest request, KanbanService kanban, CancellationToken ct) => kanban.UpdateTaskAsync(id, request, ct));
        group.MapDelete("/tasks/{id:guid}", (Guid id, KanbanService kanban, CancellationToken ct) => NoContent(kanban.DeleteTaskAsync(id, ct)));
        group.MapPut("/tasks/{id:guid}/move", (Guid id, MoveTaskRequest request, KanbanService kanban, CancellationToken ct) => NoContent(kanban.MoveTaskAsync(id, request.ColumnId, request.Index, ct)));
        group.MapPut("/tasks/{id:guid}/done", (Guid id, KanbanService kanban, CancellationToken ct) => NoContent(kanban.SetDoneAsync(id, true, ct)));
        group.MapDelete("/tasks/{id:guid}/done", (Guid id, KanbanService kanban, CancellationToken ct) => NoContent(kanban.SetDoneAsync(id, false, ct)));
    }

    public async Task<ModuleHome> HomeAsync(AppDbContext db, Guid userId, DateOnly today, DateOnly until, CancellationToken ct)
    {
        var tasks = db.Set<BoardTask>().Where(t => t.Column.Board.UserId == userId);
        var due = await tasks
            .Where(t => t.DueDate <= until && (t.DoneAtUtc == null || t.DueDate == today))
            .Select(t => new { t.Id, t.Title, t.DueDate, t.DueTime, t.DoneAtUtc, t.Column.BoardId })
            .ToListAsync(ct);
        return new ModuleHome(
            await tasks.CountAsync(t => t.DoneAtUtc == null, ct),
            due.Select(t => new HomeItem(Id, t.Id.ToString(), t.Title, t.DueDate!.Value, t.DueTime, t.DoneAtUtc is not null, $"/zadania/{t.BoardId}/{t.Id}")).ToList());
    }

    public async Task MoveUserDataAsync(AppDbContext db, Guid fromUserId, Guid toUserId, CancellationToken ct) =>
        await db.Set<Board>().Where(b => b.UserId == fromUserId).ExecuteUpdateAsync(s => s.SetProperty(b => b.UserId, toUserId), ct);

    private static async Task<IResult> NoContent(Task work)
    {
        await work;
        return Results.NoContent();
    }
}
