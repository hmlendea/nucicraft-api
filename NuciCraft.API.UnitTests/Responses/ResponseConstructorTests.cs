using System;
using System.Collections.Generic;

using NUnit.Framework;

using NuciCraft.API.Responses;
using NuciCraft.API.Service.Models;

namespace NuciCraft.API.UnitTests.Responses
{
    [TestFixture]
    public sealed class ResponseConstructorTests
    {
        [Test]
        public void GivenAnItem_WhenConstructingItsResponse_ThenAllValuesAreCopied()
        {
            Item item = new()
            {
                Identifier = "minecraft:stone",
                MinecraftId = "minecraft:stone",
                BukkitId = "STONE",
                SignIds = ["stone", "rock"]
            };

            GetItemResponse response = new(item);

            Assert.Multiple(() =>
            {
                Assert.That(response.Identifier, Is.EqualTo(item.Identifier));
                Assert.That(response.MinecraftId, Is.EqualTo(item.MinecraftId));
                Assert.That(response.BukkitId, Is.EqualTo(item.BukkitId));
                Assert.That(response.SignIds, Is.SameAs(item.SignIds));
            });
        }

        [Test]
        public void GivenAZoneType_WhenConstructingItsResponse_ThenAllValuesAreCopied()
        {
            ZoneType zoneType = new()
            {
                Identifier = "city",
                Categories = ["settlement", "civilian"],
                Name = new() { English = "City" }
            };

            GetZoneTypeResponse response = new(zoneType);

            Assert.Multiple(() =>
            {
                Assert.That(response.Identifier, Is.EqualTo(zoneType.Identifier));
                Assert.That(response.Categories, Is.SameAs(zoneType.Categories));
                Assert.That(response.Name, Is.SameAs(zoneType.Name));
            });
        }

        [Test]
        public void GivenAHome_WhenConstructingItsResponse_ThenAllValuesAreCopied()
        {
            Home home = new()
            {
                Identifier = "solara",
                CreatedDT = new DateTimeOffset(2026, 8, 14, 0, 0, 0, TimeSpan.Zero),
                Name = new() { English = "Solara" },
                Player = "IlarionPintilie",
                Location = new() { World = "world" }
            };

            GetHomeResponse response = new(home);

            Assert.Multiple(() =>
            {
                Assert.That(response.Identifier, Is.EqualTo(home.Identifier));
                Assert.That(response.CreatedDT, Is.EqualTo(home.CreatedDT));
                Assert.That(response.Name, Is.SameAs(home.Name));
                Assert.That(response.Player, Is.EqualTo(home.Player));
                Assert.That(response.Location, Is.SameAs(home.Location));
            });
        }

        [Test]
        public void GivenAPlayerWithoutADisplayName_WhenConstructingItsResponse_ThenTheUsernameIsUsed()
        {
            Player player = new()
            {
                Identifier = "player-id",
                Username = "IlarionPintilie",
                DisplayName = null
            };

            GetPlayerResponse response = new(player);

            Assert.That(response.DisplayName, Is.EqualTo(player.Username));
        }

        [Test]
        public void GivenAPlayerWithADisplayName_WhenConstructingItsResponse_ThenTheDisplayNameIsUsed()
        {
            Player player = new()
            {
                Identifier = "player-id",
                Username = "IlarionPintilie",
                DisplayName = "Ilarion"
            };

            GetPlayerResponse response = new(player);

            Assert.That(response.DisplayName, Is.EqualTo("Ilarion"));
        }

        [Test]
        public void GivenAPlayer_WhenConstructingItsResponse_ThenThePlayerValuesAreCopied()
        {
            Player player = new()
            {
                Identifier = "player-id",
                Username = "IlarionPintilie",
                IsBanned = true,
                BannedReason = "Repeated rule violations",
                Settings = new()
            };

            GetPlayerResponse response = new(player);

            Assert.Multiple(() =>
            {
                Assert.That(response.Identifier, Is.EqualTo(player.Identifier));
                Assert.That(response.Username, Is.EqualTo(player.Username));
                Assert.That(response.IsBanned, Is.EqualTo(player.IsBanned));
                Assert.That(response.BannedReason, Is.EqualTo(player.BannedReason));
                Assert.That(response.Settings, Is.SameAs(player.Settings));
            });
        }
    }
}
