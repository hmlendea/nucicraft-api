using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

using NuciDAL.Repositories;

using NuciLog.Core;
using NuciWeb.Geolocation;

using NuciCraft.API.Configuration;
using NuciCraft.API.DataAccess.DataObjects;
using NuciCraft.API.Logging;
using NuciCraft.API.Requests;
using NuciCraft.API.Service.Anonymisation;
using NuciCraft.API.Service.Models;

namespace NuciCraft.API.Service
{
    public sealed class AccessControlService : IAccessControlService
    {
        private static string UsernameNotPermittedMessage => "This username is not permitted.";

        private static string DeniedCountryMessage => "Access is not permitted from this country.";

        private static string AnonymisationServiceMessage => "Access is not permitted via any anonymisation service.";

        private static string BuildBannedIpAddressMessage(string serverName) => $"This IP address is banned on {serverName}";

        private static string BuildBannedIpAddressOfUserMessage(string serverName) => $"This IP address is associated with a user banned on {serverName}";

        private static string BuildBannedUsernameMessage(string banReason)
        {
            if (string.IsNullOrWhiteSpace(banReason))
            {
                return "This user is banned.";
            }

            return $"This user is banned. {banReason}";
        }

        private readonly IGeolocationLookup geolocationLookup;
        private readonly AccessControlSettings settings;
        private readonly ServerSettings serverSettings;
        private readonly IAnonymisationServiceDetectorFactory anonymisationServiceDetectorFactory;
        private readonly IFileRepository<PlayerDataObject> playerRepository;
        private readonly ILogger logger;

        public AccessControlService(
            AccessControlSettings settings,
            ServerSettings serverSettings,
            IAnonymisationServiceDetectorFactory anonymisationServiceDetectorFactory,
            IFileRepository<PlayerDataObject> playerRepository,
            ILogger logger,
            IGeolocationLookup geolocationLookup)
        {
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(serverSettings);
            ArgumentNullException.ThrowIfNull(anonymisationServiceDetectorFactory);
            ArgumentNullException.ThrowIfNull(playerRepository);
            ArgumentNullException.ThrowIfNull(logger);
            ArgumentNullException.ThrowIfNull(geolocationLookup);

            this.settings = settings;
            this.serverSettings = serverSettings;
            this.anonymisationServiceDetectorFactory = anonymisationServiceDetectorFactory;
            this.playerRepository = playerRepository;
            this.logger = logger;
            this.geolocationLookup = geolocationLookup;
        }

        public Task<IpCheckResult> CheckIpAsync(CheckIpRequest request)
            => CheckIpAsync(request, CancellationToken.None);

        public async Task<IpCheckResult> CheckIpAsync(CheckIpRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            IEnumerable<LogInfo> logInfos =
            [
                new(MyLogInfoKey.IpAddress, request.IpAddress),
                new(MyLogInfoKey.Username, request.Username)
            ];

            logger.Info(
                MyOperation.CheckIp,
                OperationStatus.Started,
                logInfos);

            try
            {
                IpCheckResult response = await PerformIpCheck(request, cancellationToken);

                logger.Info(
                    MyOperation.CheckIp,
                    OperationStatus.Success,
                    logInfos);

                return response;
            }
            catch (Exception exception)
            {
                logger.Error(
                    MyOperation.CheckIp,
                    OperationStatus.Failure,
                    exception,
                    logInfos);

                throw;
            }
        }

        public Task<UsernameCheckResult> CheckUsernameAsync(CheckUsernameRequest request)
            => CheckUsernameAsync(request, CancellationToken.None);

        public async Task<UsernameCheckResult> CheckUsernameAsync(CheckUsernameRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            IEnumerable<LogInfo> logInfos =
            [
                new(MyLogInfoKey.Username, request.Username)
            ];

            logger.Info(
                MyOperation.CheckUsername,
                OperationStatus.Started,
                logInfos);

            try
            {
                UsernameCheckResult response = await PerformUsernameCheckAsync(request.Username, cancellationToken);

                logger.Info(
                    MyOperation.CheckUsername,
                    OperationStatus.Success,
                    logInfos);

                return response;
            }
            catch (Exception exception)
            {
                logger.Error(
                    MyOperation.CheckUsername,
                    OperationStatus.Failure,
                    exception,
                    logInfos);

                throw;
            }
        }

        private async Task<IpCheckResult> PerformIpCheck(CheckIpRequest request, CancellationToken cancellationToken)
        {
            PlayerDataObject[] players = [.. playerRepository.GetAll()];
            PlayerDataObject? requestedPlayer = FindPlayerByUsername(request.Username, players);

            if (settings.IsRegisteredPlayerExemptionEnabled && requestedPlayer is not null && !requestedPlayer.IsBanned)
            {
                return new IpCheckResult
                {
                    IsAllowed = true,
                    CountryCode = null,
                    DeniedReason = null
                };
            }

            if (requestedPlayer is not null && requestedPlayer.IsBanned)
            {
                return new IpCheckResult
                {
                    IsAllowed = false,
                    CountryCode = null,
                    DeniedReason = BuildBannedIpAddressOfUserMessage(serverSettings.Name)
                };
            }

            if (IsIpAddressAssociatedWithBannedPlayer(request.IpAddress, players))
            {
                return new IpCheckResult
                {
                    IsAllowed = false,
                    CountryCode = null,
                    DeniedReason = BuildBannedIpAddressDenialMessage(request.Username)
                };
            }

            return await PerformRegularIpCheck(request.IpAddress, cancellationToken);
        }

        private string BuildBannedIpAddressDenialMessage(string? username)
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                return BuildBannedIpAddressMessage(serverSettings.Name);
            }

            return BuildBannedIpAddressOfUserMessage(serverSettings.Name);
        }

        private async Task<IpCheckResult> PerformRegularIpCheck(
            string ipAddress,
            CancellationToken cancellationToken)
        {
            GeolocationResult geolocationResult = await geolocationLookup.GetGeolocation(ipAddress, cancellationToken);

            if (!geolocationResult.IsSuccessful)
            {
                return new IpCheckResult
                {
                    IsAllowed = true,
                    CountryCode = null,
                    DeniedReason = null
                };
            }

            string countryCode = geolocationResult.CountryCode;

            if (IsDeniedCountry(countryCode))
            {
                return new IpCheckResult
                {
                    IsAllowed = false,
                    CountryCode = countryCode,
                    DeniedReason = DeniedCountryMessage
                };
            }

            return await PerformAnonymisationServiceCheck(ipAddress, countryCode, cancellationToken);
        }

        private async Task<IpCheckResult> PerformAnonymisationServiceCheck(
            string ipAddress,
            string countryCode,
            CancellationToken cancellationToken)
        {
            if (await IsAnonymisationServiceDetected(ipAddress, cancellationToken))
            {
                return new IpCheckResult
                {
                    IsAllowed = false,
                    CountryCode = countryCode,
                    DeniedReason = AnonymisationServiceMessage
                };
            }

            return new IpCheckResult
            {
                IsAllowed = true,
                CountryCode = countryCode,
                DeniedReason = null
            };
        }

        private bool IsDeniedCountry(string countryCode)
            => Array.Exists(
                settings.DeniedCountries,
                deniedCountry => string.Equals(
                    deniedCountry,
                    countryCode,
                    StringComparison.OrdinalIgnoreCase));

        private static PlayerDataObject? FindPlayerByUsername(
            string? username,
            IEnumerable<PlayerDataObject> players)
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                return null;
            }

            return players.FirstOrDefault(player =>
                string.Equals(player.Username, username, StringComparison.Ordinal));
        }

        private static bool IsIpAddressAssociatedWithBannedPlayer(
            string ipAddress,
            IEnumerable<PlayerDataObject> players)
            => players.Any(player =>
                player.IsBanned &&
                string.Equals(player.LastIpAddress, ipAddress, StringComparison.Ordinal));

        private async Task<bool> IsAnonymisationServiceDetected(string ipAddress, CancellationToken cancellationToken)
        {
            AnonymisationServiceDetectionSettings detectionSettings = settings.AnonymisationServiceDetection;

            if (!detectionSettings.IsEnabled)
            {
                return false;
            }

            try
            {
                IAnonymisationServiceDetector detector = anonymisationServiceDetectorFactory.Create();

                return await detector.IsAnonymisationService(ipAddress, cancellationToken);
            }
            catch (Exception exception)
            {
                logger.Error(
                    MyOperation.CheckIp,
                    OperationStatus.Failure,
                    exception,
                    [new(MyLogInfoKey.IpAddress, ipAddress)]);

                return false;
            }
        }

        private async Task<UsernameCheckResult> PerformUsernameCheckAsync(string username, CancellationToken cancellationToken)
        {
            PlayerDataObject[] players = [.. playerRepository.GetAll()];
            PlayerDataObject? requestedPlayer = FindPlayerByUsername(username, players);

            if (requestedPlayer is not null && requestedPlayer.IsBanned)
            {
                return new UsernameCheckResult
                {
                    IsAllowed = false,
                    DeniedReason = BuildBannedUsernameMessage(requestedPlayer.BannedReason)
                };
            }

            if (settings.IsRegisteredPlayerExemptionEnabled && requestedPlayer is not null)
            {
                return new UsernameCheckResult
                {
                    IsAllowed = true,
                    DeniedReason = null
                };
            }

            if (username.Length < settings.MinimumUsernameLength)
            {
                return new UsernameCheckResult
                {
                    IsAllowed = false,
                    DeniedReason = UsernameNotPermittedMessage
                };
            }

            foreach (string pattern in settings.DeniedUsernamePatterns)
            {
                if (Regex.IsMatch(username, pattern))
                {
                    return new UsernameCheckResult
                    {
                        IsAllowed = false,
                        DeniedReason = UsernameNotPermittedMessage
                    };
                }
            }

            return new UsernameCheckResult
            {
                IsAllowed = true,
                DeniedReason = null
            };
        }
    }
}
