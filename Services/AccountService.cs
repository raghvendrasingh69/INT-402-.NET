using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using STM.Data;
using STM.Models;
using STM.Services.Interfaces;
using STM.ViewModels;

namespace STM.Services;

public class AccountService : IAccountService
{
    private readonly UserManager<IdentityUser> _users;
    private readonly AppDbContext _db;
    private readonly ILogger<AccountService> _logger;

    public AccountService(UserManager<IdentityUser> users, AppDbContext db, ILogger<AccountService> logger)
    {
        _users = users;
        _db = db;
        _logger = logger;
    }

    public async Task<bool> IsEmailAvailableAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return true;
        email = email.Trim();
        return await _users.FindByEmailAsync(email) == null
            && !await _db.AppUsers.AnyAsync(u => u.Email == email);
    }

    public async Task<IdentityResult> RegisterAsync(RegisterViewModel model)
    {
        var email = model.Email.Trim();
        var phone = string.IsNullOrWhiteSpace(model.Phone) ? null : model.Phone.Trim();

        if (!await IsEmailAvailableAsync(email))
            return IdentityResult.Failed(new IdentityError
            { Code = "DuplicateEmail", Description = "An account with this email already exists." });

        var identityUser = new IdentityUser { UserName = email, Email = email, PhoneNumber = phone };
        var created = await _users.CreateAsync(identityUser, model.Password);
        if (!created.Succeeded) return created;

        try
        {
            var role = await _users.AddToRoleAsync(identityUser, Roles.User);
            if (!role.Succeeded)
                throw new InvalidOperationException(string.Join("; ", role.Errors.Select(e => e.Description)));

            _db.AppUsers.Add(new AppUser
            {
                IdentityUserId = identityUser.Id,
                FullName = model.FullName.Trim(),
                Email = email,
                Phone = phone
            });
            await _db.SaveChangesAsync();
            return IdentityResult.Success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Registration failed after creating identity user {IdentityUserId}", identityUser.Id);
            await _users.DeleteAsync(identityUser);
            return IdentityResult.Failed(new IdentityError
            { Code = "RegistrationFailed", Description = "We could not complete your registration. Please try again." });
        }
    }

    public async Task<ProfileViewModel?> GetProfileAsync(string identityUserId)
    {
        var profile = await _db.AppUsers.FirstOrDefaultAsync(u => u.IdentityUserId == identityUserId);

        if (profile == null)
        {
            var identity = await _users.FindByIdAsync(identityUserId);
            if (identity == null) return null;

            profile = new AppUser
            {
                IdentityUserId = identity.Id,
                Email = identity.Email ?? identity.UserName ?? "",
                FullName = (identity.Email ?? "Traveller").Split('@')[0],
                Phone = identity.PhoneNumber
            };
            _db.AppUsers.Add(profile);
            await _db.SaveChangesAsync();
        }

        return new ProfileViewModel
        {
            FullName = profile.FullName,
            Email = profile.Email,
            Phone = profile.Phone,
            MemberSince = profile.CreatedAt
        };
    }

    public async Task<IdentityResult> UpdateProfileAsync(string identityUserId, ProfileViewModel model)
    {
        try
        {
            var profile = await _db.AppUsers.FirstOrDefaultAsync(u => u.IdentityUserId == identityUserId);
            if (profile == null)
                return IdentityResult.Failed(new IdentityError { Description = "Profile not found." });

            profile.FullName = model.FullName.Trim();
            profile.Phone = string.IsNullOrWhiteSpace(model.Phone) ? null : model.Phone.Trim();
            await _db.SaveChangesAsync();

            var identity = await _users.FindByIdAsync(identityUserId);
            if (identity != null)
            {
                identity.PhoneNumber = profile.Phone;
                await _users.UpdateAsync(identity);
            }
            return IdentityResult.Success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Profile update failed for {IdentityUserId}", identityUserId);
            return IdentityResult.Failed(new IdentityError { Description = "Could not save your profile. Please try again." });
        }
    }

    public Task<int?> GetAppUserIdAsync(string identityUserId) =>
        _db.AppUsers.Where(u => u.IdentityUserId == identityUserId)
                    .Select(u => (int?)u.UserId)
                    .FirstOrDefaultAsync();
}