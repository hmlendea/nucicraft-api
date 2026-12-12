using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using NuciCraft.API.Configuration;
using NuciCraft.API.Service.Anonymisation;

namespace NuciCraft.API.UnitTests.Service.Anonymisation
{
    [TestFixture]
    public sealed class AnonymisationServiceDetectorTests
    {
        private static string IpAddress => "192.0.2.1";

        private static AccessControlSettings BuildSettings()
            => BuildSettings(false);

        private static AccessControlSettings BuildSettings(bool cacheEnabled)
            => new()
            {
                AnonymisationServiceDetection = new()
                {
                    IsCacheEnabled = cacheEnabled
                }
            };

        [TestCase("true", "true")]
        [TestCase("true", "false")]
        [TestCase("false", "true")]
        [TestCase("false", "false")]
        public async Task GivenAFunkeMunkyResponse_WhenCheckingTheIp_ThenTheSuccessAndProxyFlagsDetermineTheResult(
            string success,
            string proxy)
        {
            StubHttpMessageHandler handler = StubHttpMessageHandler.ReturningJson(
                $$"""{"success":{{success.ToLowerInvariant()}},"proxy":{{proxy.ToLowerInvariant()}}}""");
            FunkeMunkyAnonymisationServiceDetector detector = new(
                BuildSettings(),
                new HttpClient(handler));

            bool result = await detector.IsAnonymisationService(IpAddress, CancellationToken.None);

            Assert.That(result, Is.EqualTo(success == "true" && proxy == "true"));
        }

        [Test]
        public async Task GivenAFunkeMunkyResponse_WhenCheckingTheIp_ThenTheIpIsEscapedInTheRequest()
        {
            StubHttpMessageHandler handler = StubHttpMessageHandler.ReturningJson(
                "{\"success\":true,\"proxy\":false}");
            FunkeMunkyAnonymisationServiceDetector detector = new(
                BuildSettings(),
                new HttpClient(handler));

            await detector.IsAnonymisationService("192.0.2.1&x=1", CancellationToken.None);

            Assert.That(handler.LastRequest!.RequestUri!.Query, Does.Contain("ip=192.0.2.1%26x%3D1"));
        }

        [TestCase("null")]
        [TestCase("{}")]
        [TestCase("{\"success\":false,\"proxy\":true}")]
        public async Task GivenAnIncompleteFunkeMunkyResponse_WhenCheckingTheIp_ThenFalseIsReturned(string response)
        {
            StubHttpMessageHandler handler = StubHttpMessageHandler.ReturningJson(response);
            FunkeMunkyAnonymisationServiceDetector detector = new(
                BuildSettings(),
                new HttpClient(handler));

            bool result = await detector.IsAnonymisationService(IpAddress, CancellationToken.None);

            Assert.That(result, Is.False);
        }

        [Test]
        public void GivenAMalformedFunkeMunkyResponse_WhenCheckingTheIp_ThenAJsonExceptionIsThrown()
        {
            StubHttpMessageHandler handler = StubHttpMessageHandler.ReturningJson("not-json");
            FunkeMunkyAnonymisationServiceDetector detector = new(
                BuildSettings(),
                new HttpClient(handler));

            Assert.That(
                () => detector.IsAnonymisationService(IpAddress, CancellationToken.None),
                Throws.InstanceOf<System.Text.Json.JsonException>());
        }

        [Test]
        public void GivenAnUnsuccessfulFunkeMunkyHttpResponse_WhenCheckingTheIp_ThenAnHttpExceptionIsThrown()
        {
            StubHttpMessageHandler handler = StubHttpMessageHandler.FailingWith(HttpStatusCode.BadGateway);
            FunkeMunkyAnonymisationServiceDetector detector = new(
                BuildSettings(),
                new HttpClient(handler));

            Assert.That(
                () => detector.IsAnonymisationService(IpAddress, CancellationToken.None),
                Throws.InstanceOf<HttpRequestException>());
        }

        [TestCase("ok", "yes", true)]
        [TestCase("OK", "YES", true)]
        [TestCase("ok", "no", false)]
        [TestCase("error", "yes", false)]
        public async Task GivenAProxyCheckResponse_WhenCheckingTheIp_ThenStatusAndProxyValueDetermineTheResult(
            string status,
            string proxy,
            bool expectedResult)
        {
            string json = "{\"status\":\"" + status + "\",\"ip\":{\"proxy\":\"" + proxy + "\"}}";
            StubHttpMessageHandler handler = StubHttpMessageHandler.ReturningJson(json);
            ProxyCheckAnonymisationServiceDetector detector = new(
                BuildSettings(),
                new HttpClient(handler));

            bool result = await detector.IsAnonymisationService(IpAddress, CancellationToken.None);

            Assert.That(result, Is.EqualTo(expectedResult));
        }

        [TestCase("null")]
        [TestCase("{}")]
        [TestCase("{\"status\":\"ok\"}")]
        public async Task GivenAnIncompleteProxyCheckResponse_WhenCheckingTheIp_ThenFalseIsReturned(string response)
        {
            StubHttpMessageHandler handler = StubHttpMessageHandler.ReturningJson(response);
            ProxyCheckAnonymisationServiceDetector detector = new(
                BuildSettings(),
                new HttpClient(handler));

            bool result = await detector.IsAnonymisationService(IpAddress, CancellationToken.None);

            Assert.That(result, Is.False);
        }

        [Test]
        public async Task GivenProxyCheckCachingEnabled_WhenCheckingTheIp_ThenTheRequestContainsTheCacheFlag()
        {
            StubHttpMessageHandler handler = StubHttpMessageHandler.ReturningJson(
                "{\"status\":\"ok\",\"ip\":{\"proxy\":\"no\"}}");
            ProxyCheckAnonymisationServiceDetector detector = new(
                BuildSettings(true),
                new HttpClient(handler));

            await detector.IsAnonymisationService(IpAddress, CancellationToken.None);

            Assert.That(handler.LastRequest!.RequestUri!.ToString(), Does.Contain("cache=true"));
        }

        [Test]
        public void GivenAnUnsuccessfulProxyCheckHttpResponse_WhenCheckingTheIp_ThenAnHttpExceptionIsThrown()
        {
            StubHttpMessageHandler handler = StubHttpMessageHandler.FailingWith(HttpStatusCode.ServiceUnavailable);
            ProxyCheckAnonymisationServiceDetector detector = new(
                BuildSettings(),
                new HttpClient(handler));

            Assert.That(
                () => detector.IsAnonymisationService(IpAddress, CancellationToken.None),
                Throws.InstanceOf<HttpRequestException>());
        }
    }
}
