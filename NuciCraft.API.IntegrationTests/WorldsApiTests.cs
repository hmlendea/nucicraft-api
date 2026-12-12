using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuciCraft.API.IntegrationTests
{
    [TestFixture]
    public sealed class WorldsApiTests
    {
        private static readonly JsonSerializerOptions JsonSerializerOptions = new(JsonSerializerDefaults.Web);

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
        public async Task GivenANewWorld_WhenCreatingReadingAndPatchingIt_ThenTheChangesPersist()
        {
            HttpResponseMessage createResponse = await client.PostAsync(
                "/worlds",
                CreateJsonContent("{\"id\":\"overworld\",\"hasWebMap\":true,\"type\":\"overworld\"}"));
            string createBody = await createResponse.Content.ReadAsStringAsync();

            Assert.That(
                createResponse.StatusCode,
                Is.EqualTo(HttpStatusCode.OK),
                createBody);

            HttpResponseMessage firstGetResponse = await client.GetAsync("/worlds/overworld");
            string firstGetBody = await firstGetResponse.Content.ReadAsStringAsync();
            using JsonDocument firstGetDocument = JsonDocument.Parse(firstGetBody);

            Assert.That(firstGetResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(
                firstGetDocument.RootElement.GetProperty("content").GetProperty("id").GetString(),
                Is.EqualTo("overworld"));

            HttpResponseMessage patchResponse = await client.PatchAsync(
                "/worlds/overworld",
                CreateJsonContent("{\"hasWebMap\":false}"));

            Assert.That(patchResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            HttpResponseMessage secondGetResponse = await client.GetAsync("/worlds/overworld");
            string secondGetBody = await secondGetResponse.Content.ReadAsStringAsync();
            using JsonDocument secondGetDocument = JsonDocument.Parse(secondGetBody);

            Assert.That(secondGetResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(
                secondGetDocument.RootElement.GetProperty("content").GetProperty("hasWebMap").GetBoolean(),
                Is.False);
        }

        [Test]
        public async Task GivenAWorldWithEveryOptionalValue_WhenCreatingIt_ThenAllValuesAreReturned()
        {
            HttpResponseMessage createResponse = await client.PostAsync(
                "/worlds",
                CreateJsonContent(
                    "{\"id\":\"overworld\",\"name\":{\"english\":\"Overworld\"},\"hasWebMap\":true,\"spawnPoint\":{\"world\":\"overworld\",\"x\":42,\"y\":64,\"z\":613},\"type\":\"overworld\"}"));

            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            HttpResponseMessage getResponse = await client.GetAsync("/worlds/overworld");
            string getBody = await getResponse.Content.ReadAsStringAsync();
            using JsonDocument document = JsonDocument.Parse(getBody);
            JsonElement world = document.RootElement.GetProperty("content");

            Assert.That(world.GetProperty("hasWebMap").GetBoolean(), Is.True);
            Assert.That(world.GetProperty("name").GetProperty("english").GetString(), Is.EqualTo("Overworld"));
            Assert.That(world.GetProperty("spawnPoint").GetProperty("x").GetSingle(), Is.EqualTo(42));
            Assert.That(world.GetProperty("spawnPoint").GetProperty("z").GetSingle(), Is.EqualTo(613));
            Assert.That(world.GetProperty("type").GetProperty("externalName").GetString(), Is.EqualTo("overworld"));
        }

        [Test]
        public async Task GivenAnExistingWorld_WhenAddingItAgain_ThenTheApiReturnsConflict()
        {
            await client.PostAsync(
                "/worlds",
                CreateJsonContent("{\"id\":\"overworld\"}"));

            HttpResponseMessage duplicateResponse = await client.PostAsync(
                "/worlds",
                CreateJsonContent("{\"id\":\"overworld\"}"));

            Assert.That(duplicateResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        }

        [TestCase("unknown")]
        [TestCase("")]
        public async Task GivenAnUnrecognisedWorldType_WhenCreatingAWorld_ThenTheOverworldTypeIsUsed(string type)
        {
            HttpResponseMessage createResponse = await client.PostAsync(
                "/worlds",
                CreateJsonContent($"{{\"id\":\"overworld\",\"type\":\"{type}\"}}"));

            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            HttpResponseMessage getResponse = await client.GetAsync("/worlds/overworld");
            string getBody = await getResponse.Content.ReadAsStringAsync();
            using JsonDocument document = JsonDocument.Parse(getBody);

            Assert.That(
                document.RootElement.GetProperty("content").GetProperty("type").GetProperty("externalName").GetString(),
                Is.EqualTo("overworld"));
        }

        [Test]
        public async Task GivenAnAbsentWorld_WhenPatchingIt_ThenTheApiReturnsNotFound()
        {
            HttpResponseMessage response = await client.PatchAsync(
                "/worlds/absent",
                CreateJsonContent("{\"hasWebMap\":true}"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }

        private static StringContent CreateJsonContent(string content)
            => new(content, Encoding.UTF8, "application/json");
    }
}