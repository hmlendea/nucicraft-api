using System;
using System.IO;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using NuciAPI.Middleware.ExceptionHandling;
using NuciAPI.Middleware.Logging;
using NuciAPI.Middleware.Security;

using NuciDAL.Repositories;

using NuciCraft.API.Configuration;
using NuciCraft.API.DataAccess.DataObjects;

namespace NuciCraft.API
{
    public sealed class Startup(IConfiguration configuration)
    {
        public IConfiguration Configuration => configuration;

        public void ConfigureServices(IServiceCollection services)
        {
            services
                .AddControllers()
                .AddMvcOptions(options =>
                {
                    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                });

            services
                .AddConfigurations(Configuration)
                .AddNuciApiScannerProtection()
                .AddCustomServices();
        }

        public void Configure(
            IApplicationBuilder applicationBuilder,
            IWebHostEnvironment environment)
        {
            PrepareStoreDirectories(applicationBuilder);

            applicationBuilder.UseNuciApiExceptionHandling();
            applicationBuilder.UseNuciApiScannerProtection();
            applicationBuilder.UseNuciApiGeolocationBlacklist();
            applicationBuilder.UseNuciApiRequestLogging();

            if (environment.IsDevelopment())
            {
                applicationBuilder.UseDeveloperExceptionPage();
            }

            applicationBuilder.UseHttpsRedirection();
            applicationBuilder.UseDefaultFiles();
            applicationBuilder.UseStaticFiles();
            applicationBuilder.UseRouting();
            applicationBuilder.UseAuthorization();

            applicationBuilder.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
            });
        }

        private static void PrepareStoreDirectories(IApplicationBuilder applicationBuilder)
        {
            DataStoreSettings dataStoreSettings = applicationBuilder.ApplicationServices.GetRequiredService<IOptionsMonitor<DataStoreSettings>>().CurrentValue;

            CreateStoreIfMissing(dataStoreSettings.RtpLocationsStorePath);
            CreateStoreIfMissing(dataStoreSettings.PlayersStorePath);
            CreateStoreIfMissing(dataStoreSettings.CountriesStorePath);
            CreateStoreIfMissing(dataStoreSettings.HomesStorePath);
            CreateStoreIfMissing(dataStoreSettings.ItemsStorePath);
            CreateStoreIfMissing(dataStoreSettings.WorldsStorePath);
            CreateStoreIfMissing(dataStoreSettings.ZonesStorePath);
            CreateStoreIfMissing(dataStoreSettings.ZoneTypesStorePath);
        }

        private static void CreateStoreIfMissing(string storePath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(storePath);

            string storeDirectory = Path.GetDirectoryName(storePath);

            if (!Directory.Exists(storeDirectory))
            {
                Directory.CreateDirectory(storeDirectory);
            }

            if (!File.Exists(storePath))
            {
                File.WriteAllText(storePath, "[]");
            }
        }
    }
}
