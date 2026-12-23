using System.Text.RegularExpressions;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Core.Communication;

namespace WorkerMarketplace.Tests.Unit;

/// <summary>The notification texts and links (step 8.1): both languages, lock-screen safe, links the apps open.</summary>
public sealed partial class NotificationCatalogTests
{
    [Fact]
    public void Every_text_exists_in_both_languages_and_uses_only_safe_placeholders()
    {
        foreach (var (messageType, rule) in NotificationCatalog.All)
        {
            Assert.NotEmpty(rule.Audiences);
            foreach (var audience in rule.Audiences)
            {
                var t = audience.Text;
                foreach (var text in new[] { t.TitleEn, t.BodyEn, t.TitleNe, t.BodyNe })
                {
                    Assert.False(string.IsNullOrWhiteSpace(text), messageType);
                    Assert.All(Placeholder().Matches(text), m => Assert.Contains(m.Value, new[] { "{name}", "{service}", "{case}" }));
                    Assert.True(text.Length <= 150, messageType);
                }

                // The Nepali text uses the same placeholders as the English one.
                Assert.Equal(Placeholder().Matches(t.BodyEn).Select(m => m.Value).Order(),
                    Placeholder().Matches(t.BodyNe).Select(m => m.Value).Order());
            }
        }
    }

    [Theory]
    [InlineData(NotificationSide.Customer, "/bookings/abc", "workermarketplace://booking/abc")]
    [InlineData(NotificationSide.Customer, "/bookings/abc/quotes", "workermarketplace://booking/abc/prices")]
    [InlineData(NotificationSide.Customer, "/quotes/r1", "workermarketplace://quotes/r1")]
    [InlineData(NotificationSide.Provider, "/work/jobs/abc", "workermarketplace-provider://work/job/abc")]
    [InlineData(NotificationSide.Provider, "/work/requests/r1", "workermarketplace-provider://work/request/r1")]
    [InlineData(NotificationSide.Provider, "/cases/c1", "workermarketplace-provider://cases/c1")]
    [InlineData(NotificationSide.Provider, "/work/reviews", null)]
    [InlineData(NotificationSide.Customer, "/work/jobs/abc", null)]
    [InlineData(NotificationSide.Customer, null, null)]
    public void Website_paths_become_the_right_apps_links(NotificationSide side, string? deepLink, string? expected) =>
        Assert.Equal(expected, NotificationLinks.AppUrl(side, deepLink));

    [GeneratedRegex(@"\{[a-z]+\}")]
    private static partial Regex Placeholder();
}
