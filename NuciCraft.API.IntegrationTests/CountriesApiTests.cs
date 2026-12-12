using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuciCraft.API.IntegrationTests
{
    [TestFixture]
    public sealed class CountriesApiTests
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
        public async Task GivenACountry_WhenCreatingReadingListingAndPatchingIt_ThenTheChangesPersist()
        {
            HttpResponseMessage createResponse = await client.PostAsync(
                "/countries",
                "{\"id\":\"nucilandia\",\"leader\":\"Ilarion Pintilie\"}".CreateJsonContent());
            HttpResponseMessage getResponse = await client.GetAsync("/countries/nucilandia");
            HttpResponseMessage listResponse = await client.GetAsync("/countries");
            HttpResponseMessage patchResponse = await client.PatchAsync(
                "/countries/nucilandia",
                "{\"leader\":\"Vasile Ciupitu\"}".CreateJsonContent());
            HttpResponseMessage updatedGetResponse = await client.GetAsync("/countries/nucilandia");
            string updatedGetBody = await updatedGetResponse.Content.ReadAsStringAsync();

            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(listResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(patchResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(updatedGetResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(updatedGetBody, Does.Contain("Vasile Ciupitu"));
        }

        [Test]
        public async Task GivenAStoredCountry_WhenPatchingLocalisedValues_ThenExistingValuesArePreserved()
        {
            await CreateCountryAsync("nucilandia");

            HttpResponseMessage patchResponse = await client.PatchAsync(
                "/countries/nucilandia",
                "{\"name\":{\"english\":\"Nucilandia\",\"romanian\":\"Nucilandia\"},\"leaderTitle\":{\"english\":\"Queen\"}}"
                    .CreateJsonContent());
            JsonElement country = await ReadContentAsync(await client.GetAsync("/countries/nucilandia"));

            Assert.That(patchResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(country.GetProperty("leader").GetString(), Is.EqualTo("Ilarion Pintilie"));
            Assert.That(country.GetProperty("name").GetProperty("english").GetString(), Is.EqualTo("Nucilandia"));
            Assert.That(country.GetProperty("name").GetProperty("romanian").GetString(), Is.EqualTo("Nucilandia"));
            Assert.That(country.GetProperty("leaderTitle").GetProperty("english").GetString(), Is.EqualTo("Queen"));
        }

        [Test]
        public async Task GivenAnExistingCountry_WhenAddingItAgain_ThenTheApiReturnsConflict()
        {
            await CreateCountryAsync("nucilandia");

            HttpResponseMessage response = await client.PostAsync(
                "/countries",
                "{\"id\":\"nucilandia\",\"leader\":\"Vasile Ciupitu\"}".CreateJsonContent());

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        }

        [Test]
        public async Task GivenAnAbsentCountry_WhenPatchingIt_ThenTheApiReturnsNotFound()
        {
            HttpResponseMessage response = await client.PatchAsync(
                "/countries/missing",
                "{\"leader\":\"Vasile Ciupitu\"}".CreateJsonContent());

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }

        [Test]
        public async Task GivenSeveralCountries_WhenListingThem_ThenEveryCountryIsReturned()
        {
            await CreateCountryAsync("nucilandia");
            await CreateCountryAsync("astora");

            JsonElement content = await ReadContentAsync(await client.GetAsync("/countries"));
            string[] identifiers = [.. content.GetProperty("countries").EnumerateArray()
                .Select(country => country.GetProperty("identifier").GetString()!)];

            Assert.That(identifiers, Is.EquivalentTo(new[] { "nucilandia", "astora" }));
            Assert.That(content.GetProperty("count").GetInt32(), Is.EqualTo(2));
        }

        private async Task CreateCountryAsync(string identifier)
        {
            HttpResponseMessage response = await client.PostAsync(
                "/countries",
                $"{{\"id\":\"{identifier}\",\"name\":{{\"english\":\"Nucilandia\"}},\"leader\":\"Ilarion Pintilie\"}}".CreateJsonContent());

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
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