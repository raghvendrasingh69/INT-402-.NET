using Microsoft.AspNetCore.Identity;
using STM.ViewModels;

namespace STM.Services.Interfaces;

public interface IAccountService
{
    Task<IdentityResult> RegisterAsync(RegisterViewModel model);
    Task<bool> IsEmailAvailableAsync(string email);
    Task<ProfileViewModel?> GetProfileAsync(string identityUserId);
    Task<IdentityResult> UpdateProfileAsync(string identityUserId, ProfileViewModel model);
    Task<int?> GetAppUserIdAsync(string identityUserId);
}