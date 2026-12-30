using NeverMind.Data;

namespace NeverMind.Api.Modules;

/// <summary>One line of the home screen: something due today or in the next days, or overdue.</summary>
public sealed record HomeItem(string Module, string Id, string Title, DateOnly Date, TimeOnly? Time, bool Done, string Url, decimal? Amount = null);

/// <param name="Count">Number on the module's tile.</param>
public sealed record ModuleHome(int Count, IReadOnlyList<HomeItem> Items);

/// <summary>
/// An independent tool of the application (reminders, kanban…). Every class implementing this interface is
/// found at startup, so adding a module means adding a folder. Modules never reference each other.
/// </summary>
public interface IAppModule
{
    /// <summary>The same id as in the frontend (src/web/src/modules).</summary>
    string Id { get; }

    void AddServices(IServiceCollection services);

    /// <summary>Gets a route group that already requires a signed-in user: /api/{id}.</summary>
    void MapEndpoints(RouteGroupBuilder group);

    /// <summary>Overdue items and items due between <paramref name="today"/> and <paramref name="until"/>.</summary>
    Task<ModuleHome> HomeAsync(AppDbContext db, Guid userId, DateOnly today, DateOnly until, CancellationToken ct);

    /// <summary>Moves everything a guest has created to the account they signed in to.</summary>
    Task MoveUserDataAsync(AppDbContext db, Guid fromUserId, Guid toUserId, CancellationToken ct);

    /// <summary>Tools of this module for AI assistants (server.WithTools&lt;T&gt;()). Optional.</summary>
    void AddMcpTools(IMcpServerBuilder server)
    {
    }

    /// <summary>How an assistant should use these tools, in English. Optional.</summary>
    string? McpInstructions => null;
}

/// <summary>
/// A request a module refuses: wrong input, something missing, a limit. The message is shown to the user.
/// The API answers with the status code, an MCP tool with an error result.
/// </summary>
public sealed class ModuleException(string message, string code = "invalid", int status = StatusCodes.Status400BadRequest) : Exception(message)
{
    public string Code { get; } = code;

    public int Status { get; } = status;

    public static ModuleException NotFound() =>
        new(L.T("Nie znaleziono. Możliwe, że zostało usunięte.", "Not found. It may have been deleted."), "not_found", StatusCodes.Status404NotFound);
}

public static class ModuleRegistration
{
    public static IReadOnlyList<IAppModule> AddAppModules(this IServiceCollection services)
    {
        var modules = typeof(IAppModule).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.IsAssignableTo(typeof(IAppModule)))
            .Select(t => (IAppModule)Activator.CreateInstance(t)!)
            .OrderBy(m => m.Id)
            .ToList();
        foreach (var module in modules)
        {
            services.AddSingleton(module);
            module.AddServices(services);
        }
        return modules;
    }

    public static void MapAppModules(this IEndpointRouteBuilder app)
    {
        foreach (var module in app.ServiceProvider.GetServices<IAppModule>())
        {
            var group = app.MapGroup($"/api/{module.Id}").RequireAuthorization();
            group.AddEndpointFilter(async (context, next) =>
            {
                try
                {
                    return await next(context);
                }
                catch (ModuleException ex)
                {
                    return Auth.AuthEndpoints.Error(ex.Status, ex.Code, ex.Message);
                }
            });
            module.MapEndpoints(group);
        }

        app.MapGet("/api/home", async (IEnumerable<IAppModule> modules, AppDbContext db, Account.CurrentUser me, CancellationToken ct) =>
        {
            var today = await me.TodayAsync(ct);
            var counts = new Dictionary<string, int>();
            var items = new List<HomeItem>();
            foreach (var module in modules)
            {
                var home = await module.HomeAsync(db, me.Id, today, today.AddDays(7), ct);
                counts[module.Id] = home.Count;
                items.AddRange(home.Items);
            }
            return new { today, counts, items = items.OrderBy(i => i.Date).ThenBy(i => i.Time ?? TimeOnly.MaxValue).ThenBy(i => i.Title) };
        }).RequireAuthorization();
    }
}
