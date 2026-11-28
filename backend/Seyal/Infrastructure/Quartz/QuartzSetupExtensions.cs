using Quartz;
using Seyal.Features.Announcements;
using Seyal.Features.BackgroundJobs;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.Features.Notifications.Inbox;

namespace Seyal.Infrastructure.Quartz;

public static class QuartzSetupExtensions
{
    public static IServiceCollection AddSeyalQuartz(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddQuartz(q =>
        {
            q.ConfigureScheduler(options =>
            {
                options.InstanceName = "Seyal Quartz Scheduler";
                options.InstanceId = "SeyalScheduler";
            });

            if (configuration["ASPNETCORE_ENVIRONMENT"] == "Testing")
                q.UseInMemoryStore();
            else
            {
                q.UsePersistentStore(s =>
                {
                    s.UsePostgres(postgres =>
                    {
                        postgres.ConnectionString = configuration.GetConnectionString("DefaultConnection")!;
                    });
                    s.ConfigureStore(o => { o.TablePrefix = "public.qrtz_"; });
                    s.UseSystemTextJsonSerializer();
                    s.UseClustering(c =>
                    {
                        c.CheckinMisfireThreshold = TimeSpan.FromSeconds(20);
                        c.CheckinInterval = TimeSpan.FromSeconds(10);
                    });
                });
            }

            q.AddJob<AnnouncementPublicationJob>(o => o.WithIdentity("AnnouncementPublication"));
            q.AddTrigger(o => o.ForJob("AnnouncementPublication").WithIdentity("announcement-publication")
                               .WithSimpleSchedule(s => s.WithInterval(TimeSpan.FromMinutes(1)).RepeatForever()));

            q.AddJob<InAppNotificationRetentionJob>(o => o.WithIdentity(nameof(InAppNotificationRetentionJob)));
            q.AddTrigger(o => o.ForJob(nameof(InAppNotificationRetentionJob)).WithIdentity("inbox-retention-daily")
                               .WithCronSchedule("0 30 2 * * ?", schedule => schedule.InTimeZone(TimeZoneInfo.Utc)));

            q.AddJob<OnboardingDispatchJob>(o => o.WithIdentity(nameof(OnboardingDispatchJob)));
            q.AddTrigger(o => o.ForJob(nameof(OnboardingDispatchJob)).WithIdentity("onboarding-dispatch")
                               .WithSimpleSchedule(s => s.WithInterval(TimeSpan.FromMinutes(1)).RepeatForever()));

            // Register Jobs
            q.AddJob<EmployeeTransferLeaveSyncJob>(opts
                => opts.WithIdentity(nameof(EmployeeTransferLeaveSyncJob)).StoreDurably());
            q.AddJob<AbsentTimesheetGeneratorJob>(opts
                => opts.WithIdentity(nameof(AbsentTimesheetGeneratorJob)).StoreDurably());
            q.AddJob<EarnedLeaveBenefitJob>(opts => opts.WithIdentity(nameof(EarnedLeaveBenefitJob)).StoreDurably());
            q.AddJob<LeaveAccrualJob>(opts => opts.WithIdentity(nameof(LeaveAccrualJob)).StoreDurably());
            q.AddJob<ReimbursementRolloverJob>(opts
                => opts.WithIdentity(nameof(ReimbursementRolloverJob)).StoreDurably());
            q.AddJob<EmployeeStatusTransitionJob>(opts
                => opts.WithIdentity(nameof(EmployeeStatusTransitionJob)).StoreDurably());
            q.AddTrigger(opts => opts.ForJob(nameof(EmployeeStatusTransitionJob))
                                     .WithIdentity($"{nameof(EmployeeStatusTransitionJob)}-trigger")
                                     .WithCronSchedule(
                                         "0 0 0 * * ?",
                                         schedule => schedule
                                                     .InTimeZone(TimeZoneInfo.Utc)
                                                     .WithMisfireInstruction(
                                                         CronTriggerMisfireInstruction.FireAndProceed)));
            q.AddJob<ProductivityAggregationJob>(opts
                => opts.WithIdentity(nameof(ProductivityAggregationJob)).StoreDurably());

            // Location Telemetry Flush Job (Hourly)
            q.AddJob<HourlyRouteSyncJob>(opts => opts.WithIdentity(nameof(HourlyRouteSyncJob)).StoreDurably());
            q.AddTrigger(opts => opts.ForJob(nameof(HourlyRouteSyncJob))
                                     .WithIdentity($"{nameof(HourlyRouteSyncJob)}-trigger")
                                     .WithCronSchedule("0 0 * * * ?")); // Top of every hour

            // Stale Session Monitor Job (Every 5 minutes)
            q.AddJob<StaleSessionMonitorJob>(opts => opts.WithIdentity(nameof(StaleSessionMonitorJob)).StoreDurably());
            q.AddTrigger(opts => opts.ForJob(nameof(StaleSessionMonitorJob))
                                     .WithIdentity($"{nameof(StaleSessionMonitorJob)}-trigger")
                                     .WithCronSchedule("0 0/5 * * * ?"));

            // Master Dispatcher Job (Every minute, to reach branch-local midnight)
            q.AddJob<MasterBranchDispatcherJob>(opts => opts.WithIdentity(nameof(MasterBranchDispatcherJob)));
            q.AddTrigger(opts => opts
                                 .ForJob(nameof(MasterBranchDispatcherJob))
                                 .WithIdentity($"{nameof(MasterBranchDispatcherJob)}-trigger")
                                 .WithCronSchedule("0 * * * * ?") // Top of every minute
            );
        });

        services.AddQuartzHostedService(options => { options.WaitForJobsToComplete = true; });

        return services;
    }
}