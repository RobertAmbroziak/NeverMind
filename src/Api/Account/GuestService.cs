using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NeverMind.Api.Modules;
using NeverMind.Data;
using NeverMind.Data.Core;

namespace NeverMind.Api.Account;

public sealed class GuestService(AppDbContext db, UserManager<ApplicationUser> users, IEnumerable<IAppModule> modules)
{
    /// <summary>
    /// A guest who signs in to an account takes their data along; the empty guest account is then deleted.
    /// </summary>
    public async Task MergeIntoAsync(ApplicationUser? guest, ApplicationUser target, CancellationToken ct)
    {
        if (guest is null || !guest.IsGuest || guest.Id == target.Id) return;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var module in modules)
        {
            await module.MoveUserDataAsync(db, guest.Id, target.Id, ct);
        }
        await db.PushDevices.Where(d => d.UserId == guest.Id).ExecuteUpdateAsync(s => s.SetProperty(d => d.UserId, target.Id), ct);
        await users.DeleteAsync(guest);
        await transaction.CommitAsync(ct);
    }
}
