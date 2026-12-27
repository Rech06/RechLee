using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RechLee.Application.Abstractions.Realtime;
using RechLee.Application.Services.Admin;
using RechLee.Application.Services.Auth;
using RechLee.Application.Services.Comments;
using RechLee.Application.Services.Likes;
using RechLee.Application.Services.Messages;
using RechLee.Application.Services.Posts;
using RechLee.Application.Services.Users;
using RechLee.Application.Validators;

namespace RechLee.Application;

/// <summary>
/// Application katmanı servislerini ve FluentValidation doğrulayıcılarını DI konteynerine kaydeder.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();

        services.TryAddScoped<IRealtimeNotifier, NullRealtimeNotifier>();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IPostService, PostService>();
        services.AddScoped<ILikeService, LikeService>();
        services.AddScoped<ICommentService, CommentService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<IMessageService, MessageService>();

        return services;
    }
}
