using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuciCraft.API.IntegrationTests
{
    [TestFixture]
    public sealed class GeolocationBlacklistApiTests
    {
        private static string DeniedCountryCode => "CN";

        private static string AllowedCountryCode => "US";

        private StubHttpMessageHandler httpMessageHandler = null!;
        private AccessControlApiTestHost testHost = null!;

        [SetUp]
        public void SetUp()
        {
            httpMessageHandler = new StubHttpMessageHandler(
                _ => StubHttpMessageHandler.FailingResponse(HttpStatusCode.NotFound));
            testHost = new AccessControlApiTestHost(httpMessageHandler);
        }

        [TearDown]
        public void TearDown() => testHost.Dispose();

        [Test]
        public async Task GivenAClientFromADeniedCountry_WhenRequestingAProtectedRoute_ThenTheRequestIsForbidden()
        {
            testHost.GeolocationLookup.CountryCodeForClientIpAddress = DeniedCountryCode;
            using HttpClient client = testHost.CreateAuthorisedClient();

            HttpResponseMessage response = await client.GetAsync("/players");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }

        [Test]
        public async Task GivenAClientFromADeniedCountryWithDifferentCasing_WhenRequestingAProtectedRoute_ThenTheRequestIsForbidden()
        {
            testHost.GeolocationLookup.CountryCodeForClientIpAddress = "cn";
            using HttpClient client = testHost.CreateAuthorisedClient();

            HttpResponseMessage response = await client.GetAsync("/players");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }

        [Test]
        public async Task GivenAClientFromAnAllowedCountry_WhenRequestingAProtectedRoute_ThenTheRequestIsNotForbidden()
        {
            testHost.GeolocationLookup.CountryCodeForClientIpAddress = AllowedCountryCode;
            using HttpClient client = testHost.CreateAuthorisedClient();

            HttpResponseMessage response = await client.GetAsync("/players");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task GivenAClientFromADeniedCountry_WhenCheckingAnotherIpAddress_ThenTheRequestIsForbidden()
        {
            testHost.GeolocationLookup.CountryCodeForClientIpAddress = DeniedCountryCode;
            using HttpClient client = testHost.CreateAuthorisedClient();

            HttpResponseMessage response = await client.GetAsync(
                "/accesscontrol/check-ip?ipAddress=8.8.8.8");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }
    }
}
