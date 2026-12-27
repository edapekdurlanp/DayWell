using DayWell.Core;
using Microsoft.AspNetCore.Identity;

namespace DayWell.Api.Accounts;

/// <summary>Finds the account that belongs to an address and a password, in the browser and in the apps alike.</summary>
public sealed class PasswordCheck(UserManager<AppUser> users, SignInManager<AppUser> signIn)
{
    public async Task<Outcome<AppUser>> CheckAsync(string email, string password)
    {
        var user = await users.FindByNameAsync(email);
        var result = user is null
            ? SignInResult.Failed
            : await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            return new Problem(StatusCodes.Status401Unauthorized, "locked_out", "Too many failed attempts. Try again in a few minutes.");
        }

        return result.Succeeded
            ? user!
            : new Problem(StatusCodes.Status401Unauthorized, "wrong_credentials", "The address or the password is wrong.");
    }
}
