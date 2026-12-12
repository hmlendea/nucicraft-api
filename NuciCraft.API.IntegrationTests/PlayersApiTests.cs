using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuciCraft.API.IntegrationTests
{
    [TestFixture]
    public sealed class PlayersApiTests
    {
        private ApiTestHost testHost = null!;
        private HttpClient client = null!;

        [SetUp]
        public void SetUp()
        {
            testHost = new ApiTestHost();
            client = testHost.CreateAuthorisedClient();
        }

        [TearDown]
        public void TearDown()
        {
            client.Dispose();
            testHost.Dispose();
        }

        [Test]
        public async Task GivenAPlayer_WhenRegisteringAndUsingEveryLookupAndPatchSelector_ThenAllRoutesSucceed()
        {
            HttpResponseMessage registerResponse = await client.PostAsync(
                "/players",
                "{\"username\":\"Angetenar\",\"onlineUUID\":\"online-uuid\"}".CreateJsonContent());
            HttpResponseMessage listResponse = await client.GetAsync("/players");
            string listBody = await listResponse.Content.ReadAsStringAsync();
            using JsonDocument listDocument = JsonDocument.Parse(listBody);
            JsonElement playerElement = listDocument.RootElement
                .GetProperty("content")
                .GetProperty("players")[0];
            string identifier = playerElement.GetProperty("id").GetString()!;
            string offlineUuid = playerElement.GetProperty("offlineUUID").GetString()!;

            HttpResponseMessage getByIdentifierResponse = await client.GetAsync($"/players/{identifier}");
            HttpResponseMessage getByUsernameResponse = await client.GetAsync("/players/by-username/Angetenar");
            HttpResponseMessage getByOfflineUuidResponse = await client.GetAsync($"/players/by-offline-uuid/{offlineUuid}");
            HttpResponseMessage getByOnlineUuidResponse = await client.GetAsync("/players/by-online-uuid/online-uuid");
            HttpResponseMessage patchByIdentifierResponse = await client.PatchAsync(
                $"/players/{identifier}",
                "{\"displayName\":\"Ilarion Pintilie\"}".CreateJsonContent());
            HttpResponseMessage patchByUsernameResponse = await client.PatchAsync(
                "/players/by-username/Angetenar",
                "{}".CreateJsonContent());
            HttpResponseMessage patchByOfflineUuidResponse = await client.PatchAsync(
                $"/players/by-offline-uuid/{offlineUuid}",
                "{}".CreateJsonContent());
            HttpResponseMessage patchByOnlineUuidResponse = await client.PatchAsync(
                "/players/by-online-uuid/online-uuid",
                "{}".CreateJsonContent());

            Assert.That(registerResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(listResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(getByIdentifierResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(getByUsernameResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(getByOfflineUuidResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(getByOnlineUuidResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(patchByIdentifierResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(patchByUsernameResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(patchByOfflineUuidResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(patchByOnlineUuidResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task GivenAPlayerWithMetadata_WhenRegisteringIt_ThenTheMetadataIsReturned()
        {
            HttpResponseMessage registerResponse = await client.PostAsync(
                "/players",
                "{\"username\":\"Angetenar\",\"displayName\":\"Solaire of Astora\",\"onlineUUID\":\"online-uuid\",\"lastIpAddress\":\"203.0.113.10\",\"gender\":\"male\"}"
                    .CreateJsonContent());
            HttpResponseMessage getResponse = await client.GetAsync("/players/by-username/Angetenar");
            JsonElement player = await ReadContentAsync(getResponse);

            Assert.That(registerResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(player.GetProperty("username").GetString(), Is.EqualTo("Angetenar"));
            Assert.That(player.GetProperty("displayName").GetString(), Is.EqualTo("Solaire of Astora"));
            Assert.That(player.GetProperty("onlineUUID").GetString(), Is.EqualTo("online-uuid"));
            Assert.That(player.GetProperty("lastIpAddress").GetString(), Is.EqualTo("203.0.113.10"));
        }

        [Test]
        public async Task GivenARegisteredPlayer_WhenPatchingItByUsername_ThenTheChangeIsPersisted()
        {
            await client.PostAsync("/players", "{\"username\":\"Angetenar\"}".CreateJsonContent());

            HttpResponseMessage patchResponse = await client.PatchAsync(
                "/players/by-username/Angetenar",
                "{\"displayName\":\"Yes Man\",\"isMuted\":true}".CreateJsonContent());
            JsonElement player = await ReadContentAsync(
                await client.GetAsync("/players/by-username/Angetenar"));

            Assert.That(patchResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(player.GetProperty("displayName").GetString(), Is.EqualTo("Yes Man"));
            Assert.That(player.GetProperty("isMuted").GetBoolean(), Is.True);
        }

        [TestCase("/players/by-username/missing")]
        [TestCase("/players/by-offline-uuid/missing")]
        [TestCase("/players/by-online-uuid/missing")]
        public async Task GivenAnAbsentPlayer_WhenReadingItBySelector_ThenNotFoundIsReturned(string route)
        {
            HttpResponseMessage response = await client.GetAsync(route);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }

        [Test]
        public async Task GivenARegisteredPlayer_WhenPatchingItWithoutValues_ThenThePlayerIsUnchanged()
        {
            await client.PostAsync("/players", "{\"username\":\"Angetenar\"}".CreateJsonContent());

            HttpResponseMessage patchResponse = await client.PatchAsync(
                "/players/by-username/Angetenar",
                "{}".CreateJsonContent());
            JsonElement player = await ReadContentAsync(
                await client.GetAsync("/players/by-username/Angetenar"));

            Assert.That(patchResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(player.GetProperty("username").GetString(), Is.EqualTo("Angetenar"));
        }

        private static async Task<JsonElement> ReadContentAsync(HttpResponseMessage response)
        {
            string body = await response.Content.ReadAsStringAsync();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
            using JsonDocument document = JsonDocument.Parse(body);

            return document.RootElement.GetProperty("content").Clone();
        }
    }
}