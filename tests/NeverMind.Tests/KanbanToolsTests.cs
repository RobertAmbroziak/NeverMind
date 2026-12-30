using Xunit;
using NeverMind.Api.Kanban;
using NeverMind.Api.Modules;
using NeverMind.Data.Kanban;

namespace NeverMind.Tests;

/// <summary>What an assistant may send as a date, time or priority.</summary>
public class KanbanToolsTests
{
    [Fact]
    public void Reads_valid_values()
    {
        Assert.Equal(new DateOnly(2027, 1, 31), KanbanTools.Date("2027-01-31"));
        Assert.Equal(new TimeOnly(18, 5), KanbanTools.Time("18:05", hasDate: true));
        Assert.Equal(new TimeOnly(18, 5), KanbanTools.Time("18:05:00", hasDate: true));
        Assert.Equal(TaskPriority.High, KanbanTools.Priority("High"));
    }

    [Fact]
    public void Empty_means_no_value()
    {
        Assert.Null(KanbanTools.Date(""));
        Assert.Null(KanbanTools.Time("", hasDate: false));
        Assert.Null(KanbanTools.Priority(null));
    }

    [Fact]
    public void Refuses_anything_else()
    {
        Assert.Throws<ModuleException>(() => KanbanTools.Date("jutro"));
        Assert.Throws<ModuleException>(() => KanbanTools.Date("2027-02-30"));
        Assert.Throws<ModuleException>(() => KanbanTools.Time("25:00", hasDate: true));
        Assert.Throws<ModuleException>(() => KanbanTools.Time("18:00", hasDate: false));
        Assert.Throws<ModuleException>(() => KanbanTools.Priority("urgent"));
    }
}
