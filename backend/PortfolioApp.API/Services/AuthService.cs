using Microsoft.EntityFrameworkCore;
using PortfolioApp.API.Data;
using PortfolioApp.API.Helpers;
using PortfolioApp.API.Models.DTOs.Auth;
using PortfolioApp.API.Models.Entities;

namespace PortfolioApp.API.Services;

public class AuthService
{
    private readonly AppDbContext _db;
    private readonly JwtHelper _jwt;

    public AuthService(AppDbContext db, JwtHelper jwt)
    {
        _db = db;
        _jwt = jwt;
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterRequestDto request)
    {
        bool emailExists = await _db.Users.AnyAsync(u => u.Email == request.Email.ToLower());
        if (emailExists)
            throw new InvalidOperationException("An account with this email already exists.");

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = request.Email.ToLower().Trim(),
            PasswordHash = PasswordHelper.Hash(request.Password),
            SubscriptionPlan = "FREE"
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return BuildAuthResponse(user);
    }

    public async Task<AuthResponseDto> LoginAsync(LoginRequestDto request)
    {
        var user = await _db.Users
            .Include(u => u.Subscription)
            .FirstOrDefaultAsync(u => u.Email == request.Email.ToLower());

        if (user == null || !PasswordHelper.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedAccessException("Invalid email or password.");

        // Downgrade to FREE if PRO subscription has expired
        if (user.SubscriptionPlan == "PRO" && user.Subscription != null)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (user.Subscription.EndDate.HasValue && user.Subscription.EndDate.Value < today)
            {
                user.SubscriptionPlan = "FREE";
                user.Subscription.Status = "EXPIRED";
                await _db.SaveChangesAsync();
            }
        }

        return BuildAuthResponse(user);
    }

    private AuthResponseDto BuildAuthResponse(User user)
    {
        return new AuthResponseDto
        {
            Token = _jwt.GenerateToken(user.Id, user.Email, user.SubscriptionPlan),
            FullName = user.FullName,
            Email = user.Email,
            SubscriptionPlan = user.SubscriptionPlan
        };
    }
}
