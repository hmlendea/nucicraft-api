using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NuciWeb.Geolocation;

namespace NuciCraft.API.IntegrationTests
{
    internal sealed class StubGeolocationLookup : IGeolocationLookup
    {
        private static string AllowedStatus => "success";

        private static string AllowedCountryCode => "US";

        private readonly List<string> requestedIpAddresses = [];

        internal IReadOnlyList<string> RequestedIpAddresses
        {
            get
            {
                lock (requestedIpAddresses)
                {
                    return [.. requestedIpAddresses];
                }
            }
        }

        internal string CountryCodeForClientIpAddress { get; set; } = AllowedCountryCode;

        internal string CountryCodeForCheckedIpAddress { get; set; } = AllowedCountryCode;

        internal string ClientIpAddress { get; set; } = "127.0.0.1";

        public Task<GeolocationResult> GetGeolocation(string ipAddress)
            => GetGeolocation(ipAddress, CancellationToken.None);

        public Task<GeolocationResult> GetGeolocation(
            string ipAddress,
            CancellationToken cancellationToken)
        {
            lock (requestedIpAddresses)
            {
                requestedIpAddresses.Add(ipAddress);
            }

            string countryCode = CountryCodeForCheckedIpAddress;

            if (string.Equals(ipAddress, ClientIpAddress, StringComparison.Ordinal))
            {
                countryCode = CountryCodeForClientIpAddress;
            }

            return Task.FromResult(new GeolocationResult
            {
                Status = AllowedStatus,
                CountryCode = countryCode,
                Country = countryCode
            });
        }
    }
}
