using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

using NUnit.Framework;

using NuciDAL.Repositories;

using NuciCraft.API.DataAccess.DataObjects;

namespace NuciCraft.API.IntegrationTests
{
    [TestFixture]
    public sealed class AccessControlIpUsernameApiTests
    {
        private static string DeniedCountryCode => "CN";
        private static string AnonymisationServiceNotDetectedJson
            => """{"success":true,"proxy":false}""";

        private static bool IsAnonymisationRequest(string url)
            => url.Contains("funkemunky.cc", StringComparison.Ordinal);

        private StubHttpMessageHandler httpMessageHandler = null!;
        private AccessControlApiTestHost testHost = null!;
        private HttpClient client = null!;

        [SetUp]
        public void SetUp()
        {
            httpMessageHandler = new StubHttpMessageHandler(
                request =>
                {
                    string url = string.Empty;

                    if (request.RequestUri is not null)
                    {
                        url = request.RequestUri.ToString();
                    }

                    if (IsAnonymisationRequest(url))
                    {
                        return StubHttpMessageHandler.JsonResponse(AnonymisationServiceNotDetectedJson);
                    }

                    return StubHttpMessageHandler.FailingResponse(HttpStatusCode.NotFound);
                });

            testHost = new AccessControlApiTestHost(httpMessageHandler);
            client = testHost.CreateAuthorisedClient();
        }

        [TearDown]
        public void TearDown()
        {
            client.Dispose();
            testHost.Dispose();
        }

        [Test]
        public async Task GivenAnUnregisteredUsername_WhenCheckingADeniedIp_ThenTheIpIsDenied()
        {
            UseDeniedCountryGeolocation();

            HttpResponseMessage response = await client.GetAsync(
                "/accesscontrol/check-ip?ipAddress=8.8.8.8&username=DummyUser");
            string body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Does.Contain("\"isAllowed\":false"));
            Assert.That(body, Does.Contain("\"deniedReason\":\"Access is not permitted from this country.\""));
        }

        [Test]
        public async Task GivenARegisteredNonBannedUsername_WhenCheckingADeniedIpForAnotherAddress_ThenTheIpIsAllowed()
        {
            UseDeniedCountryGeolocation();
            RegisterPlayer("DummyUser", false);

            HttpResponseMessage response = await client.GetAsync(
                "/accesscontrol/check-ip?ipAddress=8.8.8.8&username=DummyUser");
            string body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Does.Contain("\"isAllowed\":true"));
            Assert.That(body, Does.Contain("\"deniedReason\":null"));
        }

        [Test]
        public async Task GivenARegisteredNonBannedUsername_WhenCheckingTheIp_ThenNoExternalCheckIsPerformed()
        {
            RegisterPlayer("DummyUser", false);

            await client.GetAsync("/accesscontrol/check-ip?ipAddress=8.8.8.8&username=DummyUser");

            Assert.That(
                testHost.GeolocationLookup.RequestedIpAddresses,
                Is.EqualTo(new[] { "127.0.0.1" }));
        }

        [Test]
        public async Task GivenARegisteredBannedUsername_WhenCheckingADeniedIp_ThenTheIpIsDenied()
        {
            UseDeniedCountryGeolocation();
            RegisterPlayer("GrumpyCat", true);

            HttpResponseMessage response = await client.GetAsync(
                "/accesscontrol/check-ip?ipAddress=8.8.8.8&username=GrumpyCat");
            string body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Does.Contain("\"isAllowed\":false"));
            Assert.That(body, Does.Contain("\"deniedReason\":\"This IP address is associated with a user banned on NuciCraft\""));
        }

        [Test]
        public async Task GivenNoUsername_WhenCheckingADeniedIp_ThenTheIpIsDenied()
        {
            UseDeniedCountryGeolocation();
            RegisterPlayer("DummyUser", false);

            HttpResponseMessage response = await client.GetAsync(
                "/accesscontrol/check-ip?ipAddress=8.8.8.8");
            string body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Does.Contain("\"isAllowed\":false"));
        }

        [Test]
        public async Task GivenARegisteredNonBannedUsernameWithDifferentCasing_WhenCheckingADeniedIpForAnotherAddress_ThenTheIpIsDenied()
        {
            UseDeniedCountryGeolocation();
            RegisterPlayer("DummyUser", false);

            HttpResponseMessage response = await client.GetAsync(
                "/accesscontrol/check-ip?ipAddress=8.8.8.8&username=dummyuser");
            string body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Does.Contain("\"isAllowed\":false"));
        }

        [Test]
        public async Task GivenADisabledRegisteredPlayerExemption_WhenCheckingADeniedIpForARegisteredPlayer_ThenTheIpIsDenied()
        {
            using AccessControlApiTestHost disabledTestHost = new(httpMessageHandler, false);
            using HttpClient disabledClient = disabledTestHost.CreateAuthorisedClient();

            disabledTestHost.PlayerRepository.Add(BuildPlayer("DummyUser", false));
            disabledTestHost.GeolocationLookup.ClientIpAddress = "192.0.2.1";
            disabledTestHost.GeolocationLookup.CountryCodeForCheckedIpAddress = DeniedCountryCode;
            disabledClient.DefaultRequestHeaders.Remove("X-Forwarded-For");
            disabledClient.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.1");

            HttpResponseMessage response = await disabledClient.GetAsync(
                "/accesscontrol/check-ip?ipAddress=8.8.8.8&username=DummyUser");
            string body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Does.Contain("\"isAllowed\":false"));
            Assert.That(body, Does.Contain("\"deniedReason\":\"Access is not permitted from this country.\""));
        }

        [Test]
        public async Task GivenAnIpAddressOfABannedPlayer_WhenCheckingItWithoutAUsername_ThenTheIpAddressIsDenied()
        {
            testHost.PlayerRepository.Add(BuildBannedPlayer("GrumpyCat", "8.8.8.8"));

            HttpResponseMessage response = await client.GetAsync(
                "/accesscontrol/check-ip?ipAddress=8.8.8.8");
            string body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Does.Contain("\"isAllowed\":false"));
            Assert.That(body, Does.Contain("\"deniedReason\":\"This IP address is banned on NuciCraft\""));
        }

        [Test]
        public async Task GivenAnIpAddressOfABannedPlayer_WhenCheckingItWithAUsername_ThenTheUserIsDenied()
        {
            testHost.PlayerRepository.Add(BuildBannedPlayer("GrumpyCat", "8.8.8.8"));

            HttpResponseMessage response = await client.GetAsync(
                "/accesscontrol/check-ip?ipAddress=8.8.8.8&username=DummyUser");
            string body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Does.Contain("\"isAllowed\":false"));
            Assert.That(body, Does.Contain("\"deniedReason\":\"This IP address is associated with a user banned on NuciCraft\""));
        }

        [Test]
        public async Task GivenAnIpAddressOfABannedPlayer_WhenCheckingIt_ThenNoExternalCheckIsPerformed()
        {
            testHost.PlayerRepository.Add(BuildBannedPlayer("GrumpyCat", "8.8.8.8"));

            await client.GetAsync("/accesscontrol/check-ip?ipAddress=8.8.8.8");

            Assert.That(
                testHost.GeolocationLookup.RequestedIpAddresses,
                Is.EqualTo(new[] { "127.0.0.1" }));
        }

        [Test]
        public async Task GivenARegisteredNonBannedUsernameAndAnIpAddressOfABannedPlayer_WhenCheckingTheIpForAnotherAddress_ThenTheIpIsAllowed()
        {
            testHost.PlayerRepository.Add(BuildBannedPlayer("GrumpyCat", "8.8.8.8"));
            RegisterPlayer("DummyUser", false);

            HttpResponseMessage response = await client.GetAsync(
                "/accesscontrol/check-ip?ipAddress=8.8.8.8&username=DummyUser");
            string body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Does.Contain("\"isAllowed\":true"));
            Assert.That(body, Does.Contain("\"deniedReason\":null"));
        }

        [Test]
        public async Task GivenAnIpAddressOfANonBannedPlayer_WhenCheckingIt_ThenTheIpIsAllowed()
        {
            PlayerDataObject player = BuildPlayer("IlarionPintilie", false);
            player.LastIpAddress = "8.8.8.8";

            testHost.PlayerRepository.Add(player);

            HttpResponseMessage response = await client.GetAsync(
                "/accesscontrol/check-ip?ipAddress=8.8.8.8");
            string body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Does.Contain("\"isAllowed\":true"));
        }

        private void RegisterPlayer(string username, bool isBanned)
            => testHost.PlayerRepository.Add(BuildPlayer(username, isBanned));

        private static PlayerDataObject BuildPlayer(string username, bool isBanned) => new()
        {
            Id = Guid.NewGuid().ToString(),
            Username = username,
            IsBanned = isBanned
        };

        private static PlayerDataObject BuildBannedPlayer(
            string username,
            string lastIpAddress) => new()
            {
                Id = Guid.NewGuid().ToString(),
                Username = username,
                IsBanned = true,
                LastIpAddress = lastIpAddress
            };

        private void UseDeniedCountryGeolocation()
            => testHost.GeolocationLookup.CountryCodeForCheckedIpAddress = DeniedCountryCode;
    }
}
