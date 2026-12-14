using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SocialNetwork.Application.Auth;
using SocialNetwork.Application.Comments;
using SocialNetwork.Application.Common.Abstractions;
using SocialNetwork.Application.Posts;
using SocialNetwork.Application.Storage;
using SocialNetwork.Application.Users;
using SocialNetwork.Domain.Users;
using SocialNetwork.Infrastructure.Auth;
using SocialNetwork.Infrastructure.Email;
using SocialNetwork.Infrastructure.Persistence;
using SocialNetwork.Infrastructure.Persistence.Repositories;
using SocialNetwork.Infrastructure.Sms;
using SocialNetwork.Infrastructure.Storage;

namespace SocialNetwork.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        AddSettings(services, configuration);
        AddPersistence(services, configuration);
        AddIdentity(services);

        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IFileStorage, S3FileStorage>();
        AddEmail(services, configuration);
        AddSms(services, configuration);

        services.AddHostedService<FileCleanupBackgroundService>();

        return services;
    }

    private static void AddEmail(IServiceCollection services, IConfiguration configuration)
    {
        // Задано Brevo:ApiKey → листи через HTTP API Brevo (staging на Render, де SMTP-порти заблоковані).
        // Інакше → SMTP (локально smtp4dev). Сервіси бачать лише IEmailSender і не знають, який варіант працює.
        if (!string.IsNullOrWhiteSpace(configuration[$"{BrevoSettings.SectionName}:ApiKey"]))
        {
            services.AddHttpClient<IEmailSender, BrevoApiEmailSender>(client => client.Timeout = TimeSpan.FromSeconds(10));
        }
        else
        {
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        }
    }

    private static void AddSms(IServiceCollection services, IConfiguration configuration)
    {
        // Задано Twilio:AccountSid і AuthToken → SMS через HTTP API Twilio.
        // Інакше (локально) — просто логуємо повідомлення: немає локального аналога smtp4dev для SMS.
        if (!string.IsNullOrWhiteSpace(configuration[$"{TwilioSettings.SectionName}:AccountSid"]) &&
            !string.IsNullOrWhiteSpace(configuration[$"{TwilioSettings.SectionName}:AuthToken"]))
        {
            services.AddHttpClient<ISmsSender, TwilioSmsSender>(client => client.Timeout = TimeSpan.FromSeconds(10));
        }
        else
        {
            services.AddScoped<ISmsSender, LoggingSmsSender>();
        }
    }

    private static void AddSettings(IServiceCollection services, IConfiguration configuration)
    {
        // ValidateOnStart: якщо ключ JWT не задано, застосунок впаде одразу з зрозумілою помилкою,
        // а не на першому логіні.
        services.AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(JwtSettings.SectionName))
            .Validate(s => s.Key.Length >= 32,
                "Jwt:Key має містити щонайменше 32 символи. Задайте його через dotnet user-secrets (див. README).")
            .ValidateOnStart();

        services.Configure<SmtpSettings>(configuration.GetSection(SmtpSettings.SectionName));
        services.Configure<BrevoSettings>(configuration.GetSection(BrevoSettings.SectionName));
        services.Configure<TwilioSettings>(configuration.GetSection(TwilioSettings.SectionName));
        services.Configure<StorageSettings>(configuration.GetSection(StorageSettings.SectionName));
    }

    private static void AddPersistence(IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options => options
            .UseNpgsql(configuration.GetConnectionString("DefaultConnection"),
                npgsql => npgsql.EnableRetryOnFailure())
            // Таблиці й колонки в snake_case (users, display_name) — стандарт для PostgreSQL.
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IFollowRepository, FollowRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPostRepository, PostRepository>();
        services.AddScoped<IPostLikeRepository, PostLikeRepository>();
        services.AddScoped<IPostSaveRepository, PostSaveRepository>();
        services.AddScoped<ICommentRepository, CommentRepository>();
        services.AddScoped<IFailedFileDeletionRepository, FailedFileDeletionRepository>();
    }

    private static void AddIdentity(IServiceCollection services)
    {
        // AddIdentityCore — лише UserManager і сховище, без cookie-логіну (у нас JWT).
        services.AddIdentityCore<User>(options =>
            {
                // Мають збігатися з ValidationRules у Application.
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = false;

                // false, бо реєстрація дозволена і через номер телефону (тоді Email порожній) — унікальність
                // email/телефону AuthService перевіряє сам, до створення користувача.
                options.User.RequireUniqueEmail = false;
                options.User.AllowedUserNameCharacters =
                    "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_.";

                // Блокування після 5 невдалих спроб входу на 15 хвилин (захист від перебору паролів).
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                // Підтвердження email/телефону і скидання пароля — 6-значним кодом (TOTP), а не довгим токеном
                // для посилання: фронт — мобільний застосунок, користувач вводить код з листа чи SMS. Код дійсний
                // кілька хвилин, нічого не зберігається в БД; після зміни пароля старі коди стають недійсними
                // (security stamp). ChangePhoneNumberTokenProvider лишається дефолтним DefaultPhoneProvider.
                options.Tokens.EmailConfirmationTokenProvider = TokenOptions.DefaultEmailProvider;
                options.Tokens.PasswordResetTokenProvider = TokenOptions.DefaultEmailProvider;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders()
            .AddErrorDescriber<UkrainianIdentityErrorDescriber>();

        services.AddDataProtection()
            .SetApplicationName("SocialNetwork")
            .PersistKeysToDbContext<AppDbContext>();
    }
}
