using System;
using System.Collections.Generic;

using NUnit.Framework;

using NuciCraft.API.Responses;
using NuciCraft.API.Service.Models;

namespace NuciCraft.API.UnitTests.Responses
{
    [TestFixture]
    public sealed class CollectionResponseCountTests
    {
        [TestCase(0)]
        [TestCase(2)]
        public void GivenCountries_WhenGettingTheCount_ThenTheCountryCountIsReturned(int count)
        {
            GetCountriesResponse response = new()
            {
                Countries = BuildItems(count, () => new Country())
            };

            Assert.That(response.Count, Is.EqualTo(count));
        }

        [TestCase(0)]
        [TestCase(2)]
        public void GivenHomes_WhenGettingTheCount_ThenTheHomeCountIsReturned(int count)
        {
            GetHomesResponse response = new()
            {
                Homes = BuildItems(count, () => new Home())
            };

            Assert.That(response.Count, Is.EqualTo(count));
        }

        [TestCase(0)]
        [TestCase(2)]
        public void GivenItems_WhenGettingTheCount_ThenTheItemCountIsReturned(int count)
        {
            GetItemsResponse response = new()
            {
                Items = BuildItems(count, () => new Item())
            };

            Assert.That(response.Count, Is.EqualTo(count));
        }

        [TestCase(0)]
        [TestCase(2)]
        public void GivenPlayers_WhenGettingTheCount_ThenThePlayerCountIsReturned(int count)
        {
            GetPlayersResponse response = new()
            {
                Players = BuildItems(count, () => new GetPlayerResponse(new Player()))
            };

            Assert.That(response.Count, Is.EqualTo(count));
        }

        [TestCase(0)]
        [TestCase(2)]
        public void GivenZones_WhenGettingTheCount_ThenTheZoneCountIsReturned(int count)
        {
            GetZonesResponse response = new()
            {
                Zones = BuildItems(count, () => new Zone())
            };

            Assert.That(response.Count, Is.EqualTo(count));
        }

        [TestCase(0)]
        [TestCase(2)]
        public void GivenZoneTypes_WhenGettingTheCount_ThenTheZoneTypeCountIsReturned(int count)
        {
            GetZoneTypesResponse response = new()
            {
                ZoneTypes = BuildItems(count, () => new ZoneType())
            };

            Assert.That(response.Count, Is.EqualTo(count));
        }

        [TestCase(0)]
        [TestCase(2)]
        public void GivenZoneIdentifiers_WhenGettingTheCount_ThenTheIdentifierCountIsReturned(int count)
        {
            GetZoneIdentifiersResponse response = new()
            {
                ZoneIdentifiers = BuildItems(count, () => "solara")
            };

            Assert.That(response.Count, Is.EqualTo(count));
        }

        [Test]
        public void GivenNullCountries_WhenGettingTheCount_ThenZeroIsReturned()
            => Assert.That(new GetCountriesResponse { Countries = null }.Count, Is.Zero);

        [Test]
        public void GivenNullItems_WhenGettingTheCount_ThenZeroIsReturned()
            => Assert.That(new GetItemsResponse { Items = null }.Count, Is.Zero);

        [Test]
        public void GivenNullPlayers_WhenGettingTheCount_ThenZeroIsReturned()
            => Assert.That(new GetPlayersResponse { Players = null }.Count, Is.Zero);

        [Test]
        public void GivenNullZoneTypes_WhenGettingTheCount_ThenZeroIsReturned()
            => Assert.That(new GetZoneTypesResponse { ZoneTypes = null }.Count, Is.Zero);

        [Test]
        public void GivenNullZoneIdentifiers_WhenGettingTheCount_ThenZeroIsReturned()
            => Assert.That(new GetZoneIdentifiersResponse { ZoneIdentifiers = null }.Count, Is.Zero);

        private static IEnumerable<T> BuildItems<T>(int count, Func<T> factory)
        {
            for (int index = 0; index < count; index++)
            {
                yield return factory();
            }
        }
    }
}
