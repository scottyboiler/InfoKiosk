using System;
using System.Collections.Generic;
using System.Text;
using Xunit;
using System.Net.Http;

namespace WidgetPoC.Tests
{
    public static class PurdueSchedules
    {
        public const int Football = 801;
        public const int MensBasketball = 840;
        public const int WomensBasketball = 841;
        public const int WomensVolleyball = 805;
    }

    public sealed class GetPurdueBasketball
    {
        [Fact]
        public async Task GetBasketballGames()
        {
            var httpClient = new HttpClient();
            var service = new PurdueGameService(httpClient);
            var games = await service.GetGamesAsync(
                scheduleId: PurdueSchedules.MensBasketball,
                filter: PurdueGameFilter.Upcoming);
            Assert.NotNull(games);
            Assert.NotEmpty(games);

            var upcomingGames = games.Take(3).ToList();
            await PurdueLogoLoader.LoadAsync(httpClient, upcomingGames);
            Assert.All(upcomingGames, game => Assert.NotNull(game.PurdueLogoBitmap));
            foreach (var game in upcomingGames.Where(game => !string.IsNullOrWhiteSpace(game.OpponentLogoUrl)))
            {
                Assert.NotNull(game.OpponentLogoBitmap);
            }
        }
    }
}
