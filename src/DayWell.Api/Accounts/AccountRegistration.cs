using DayWell.Api.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace DayWell.Api.Accounts;

public static class AccountRegistration
{
    public static void AddAccounts(this IHostApplicationBuilder builder)
    {
        builder.Services
            .AddIdentityCore<AppUser>(options =>
            {
                // The user name is the mail address, which the request has already checked.
                options.User.AllowedUserNameCharacters = "";

                // A long password is worth more than a short one with a digit and an exclamation mark.
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "daywell";

            // The web page and the API share one address, so no other site ever needs to send this cookie.
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
        });
        builder.Services.AddAuthorization();

        builder.Services.AddDataProtection().SetApplicationName("DayWell").PersistKeysToDbContext<AppDbContext>();
    }
}
