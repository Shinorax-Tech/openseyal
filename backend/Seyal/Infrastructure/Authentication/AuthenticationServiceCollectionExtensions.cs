using System.Security.Claims;
using Clerk.BackendAPI;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Seyal.Domain.Constants;

namespace Seyal.Infrastructure.Authentication;

public static class AuthenticationServiceCollectionExtensions
{
    public static IServiceCollection AddSeyalAuthentication(this IServiceCollection services,
                                                            IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        services.AddScoped<IUserContextService, UserContextService>();
        services.AddScoped<ClerkUserProvisioningService>();
        services.AddScoped<IPermissionCacheService, PermissionCacheService>();
        services.AddTransient<IClaimsTransformation, PermissionClaimsTransformation>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.Authority = configuration["Clerk:Authority"];
                    options.MapInboundClaims = false;
                    options.Events = new()
                    {
                        OnTokenValidated = context =>
                        {
                            if (context.Principal?.Identity is ClaimsIdentity identity)
                            {
                                foreach (var claim in identity.FindAll(c
                                             => c.Type is "organization_date" or
                                                          "permissions_loaded" or
                                                          "permission_scope" or
                                                          "permissions" or
                                                          "seyal_user_id" or
                                                          "organization_id" or
                                                          "employee_id").ToList())
                                    identity.RemoveClaim(claim);
                            }

                            return Task.CompletedTask;
                        }
                    };

                    options.TokenValidationParameters = new()
                    {
                        ValidateIssuerSigningKey = true,
                        ValidateIssuer = true,
                        ValidIssuer = configuration["Clerk:ValidIssuer"],
                        ValidateAudience = false,
                        NameClaimType = "sub",
                        RoleClaimType = "role",
                        ClockSkew = TimeSpan.Zero
                    };
                });

        services.AddAuthorization(options =>
        {
            foreach (var permission in AppPermissions.All)
            {
                options.AddPolicy(
                    permission,
                    policy => policy.RequireAuthenticatedUser().RequireClaim("permissions", permission));
            }
        });

        // Clerk SDK Registration
        services.AddSingleton<IClerkBackendApi>(_ =>
        {
            var secretKey = configuration["Clerk:SecretKey"] ?? string.Empty;

            return new ClerkBackendApi(secretKey);
        });

        return services;
    }
}