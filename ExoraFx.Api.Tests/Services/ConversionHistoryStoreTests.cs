using ExoraFx.Api.Configuration;
using ExoraFx.Api.Models;
using ExoraFx.Api.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ExoraFx.Api.Tests.Services;

public class ConversionHistoryStoreTests : IDisposable
{
    private readonly string _dbPath;
    private readonly SqliteConnectionFactory _factory;

    public ConversionHistoryStoreTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"history-{Guid.NewGuid():N}.db");
        _factory = new SqliteConnectionFactory(Options.Create(new StorageSettings { DatabasePath = _dbPath }));
        new SchemaInitializer(_factory, NullLogger<SchemaInitializer>.Instance).Initialize();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
        if (File.Exists(_dbPath + "-shm"))
            File.Delete(_dbPath + "-shm");
        if (File.Exists(_dbPath + "-wal"))
            File.Delete(_dbPath + "-wal");
    }

    private SqliteConversionHistoryStore CreateStore() => new(_factory);

    private static ConvertResult Forward(string from, decimal fromAmount, decimal toAmount, decimal profitUah, decimal? profitEur = null, string bank = "monobank") =>
        new()
        {
            From = from.ToUpperInvariant(),
            To = "UAH",
            FromAmount = fromAmount,
            ToAmount = toAmount,
            OfficialRate = 41m,
            EffectiveRate = 38m,
            MarginPercent = 7.5m,
            ProfitUah = profitUah,
            ProfitEur = profitEur,
            Bank = bank,
            IsStale = false,
            CalculatedAt = DateTime.UtcNow.ToString("o"),
            RateAgeSec = 0,
        };

    private static ConvertResult Reverse(string foreignCur, decimal uahAmount, decimal foreignAmount, decimal profitUah, decimal? profitEur = null, string bank = "monobank") =>
        new()
        {
            From = "UAH",
            To = foreignCur.ToUpperInvariant(),
            FromAmount = uahAmount,
            ToAmount = foreignAmount,
            OfficialRate = 41m,
            EffectiveRate = 38m,
            MarginPercent = 7.5m,
            ProfitUah = profitUah,
            ProfitEur = profitEur,
            Bank = bank,
            IsStale = false,
            CalculatedAt = DateTime.UtcNow.ToString("o"),
            RateAgeSec = 0,
        };

    [Fact]
    public void Append_NewEntry_StoredAndReturnsEntryNo()
    {
        var store = CreateStore();
        var no = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        Assert.Equal(1L, no);
        var page = store.GetPage(1L, 0, 10);
        Assert.Single(page);
        Assert.Equal(1L, page[0].EntryNo);
    }

    [Fact]
    public void Append_EntryNo_IncrementsPerUser()
    {
        var store = CreateStore();
        var n1 = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));
        var n2 = store.Append(1L, "@op", "user", Forward("usd", 50m, 2000m, 150m));

        Assert.Equal(1L, n1);
        Assert.Equal(2L, n2);
    }

    [Fact]
    public void Append_EntryNo_IsIsolatedBetweenUsers()
    {
        var store = CreateStore();
        var u1n1 = store.Append(1L, "@a", "user", Forward("eur", 100m, 4000m, 300m));
        var u2n1 = store.Append(2L, "@b", "user", Forward("usd", 200m, 8000m, 500m));
        var u1n2 = store.Append(1L, "@a", "user", Forward("eur", 50m, 2000m, 150m));

        Assert.Equal(1L, u1n1);
        Assert.Equal(1L, u2n1);
        Assert.Equal(2L, u1n2);
    }

    [Fact]
    public void Delete_DoesNotRenumberRemaining()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));
        store.Append(1L, "@op", "user", Forward("usd", 50m, 2000m, 150m));
        store.Append(1L, "@op", "user", Forward("pln", 500m, 5000m, 385m));

        Assert.True(store.Delete(1L, 2L));

        var page = store.GetPage(1L, 0, 10);
        Assert.Equal(2, page.Count);
        Assert.Contains(page, e => e.EntryNo == 1);
        Assert.Contains(page, e => e.EntryNo == 3);
        Assert.DoesNotContain(page, e => e.EntryNo == 2);
    }

    [Fact]
    public void Backfill_AssignsEntryNoToLegacyRows()
    {
        using (var conn = _factory.Open())
        {
            using var drop = conn.CreateCommand();
            drop.CommandText = "DROP INDEX IF EXISTS ux_history_user_entry_no";
            drop.ExecuteNonQuery();

            using var seed = conn.CreateCommand();
            seed.CommandText =
                """
                INSERT INTO conversion_history (entry_no, user_id, user_name, user_role, from_currency, to_currency, from_amount, to_amount, bank, margin_percent, profit_uah, profit_eur, created_at_utc)
                VALUES (0, 1, '@a', 'user', 'EUR', 'UAH', 100, 4000, 'monobank', 7.7, 300, NULL, '2026-05-01T10:00:00.0000000Z'),
                       (0, 1, '@a', 'user', 'USD', 'UAH',  50, 2000, 'monobank', 7.7, 150, NULL, '2026-05-02T10:00:00.0000000Z'),
                       (0, 2, '@b', 'user', 'PLN', 'UAH', 500, 5000, 'monobank', 7.7, 385, NULL, '2026-05-01T10:00:00.0000000Z')
                """;
            seed.ExecuteNonQuery();
        }

        new SchemaInitializer(_factory, NullLogger<SchemaInitializer>.Instance).Initialize();

        var store = CreateStore();
        var u1Page = store.GetPage(1L, 0, 10);
        var u2Page = store.GetPage(2L, 0, 10);

        Assert.Equal(2, u1Page.Count);
        Assert.Contains(u1Page, e => e.EntryNo == 1);
        Assert.Contains(u1Page, e => e.EntryNo == 2);
        Assert.Single(u2Page);
        Assert.Equal(1L, u2Page[0].EntryNo);
    }

    [Fact]
    public void GetStats_AggregatesAllEntries()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m, profitEur: 7.5m));
        store.Append(1L, "@op", "user", Forward("usd", 50m, 2000m, 150m));
        store.Append(1L, "@op", "user", Forward("eur", 999m, 39960m, 3000m));

        var stats = store.GetStats(1L);

        Assert.Equal(3, stats.TotalCount);
        Assert.Equal(1099m, stats.SoldByCurrency["eur"].Foreign);
        Assert.Equal(43960m, stats.SoldByCurrency["eur"].Uah);
        Assert.Equal(50m, stats.SoldByCurrency["usd"].Foreign);
        Assert.Equal(2000m, stats.SoldByCurrency["usd"].Uah);
        Assert.Empty(stats.BoughtByCurrency);
        Assert.Equal(3450m, stats.ProfitUah);
        Assert.Equal(7.5m, stats.ProfitEur);
        Assert.Equal("monobank", stats.TopBank);
        Assert.Equal(3, stats.TopBankCount);
    }

    [Fact]
    public void GetStats_EmptyResult_AllProfitFieldsZero()
    {
        var store = CreateStore();

        var stats = store.GetStats(1L);

        Assert.Equal(0, stats.TotalCount);
        Assert.Equal(0m, stats.ProfitUah);
        Assert.Equal(0m, stats.ProfitEur);
    }

    [Fact]
    public void GetStats_ReverseTrade_TracksAsBought()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Reverse("eur", 5000m, 121.5m, 350m));

        var stats = store.GetStats(1L);

        Assert.Equal(121.5m, stats.BoughtByCurrency["eur"].Foreign);
        Assert.Equal(5000m, stats.BoughtByCurrency["eur"].Uah);
        Assert.Empty(stats.SoldByCurrency);
    }

    [Fact]
    public void GetStats_TopBank_PicksMostFrequent()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m, bank: "privatbank"));
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m, bank: "monobank"));
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m, bank: "monobank"));

        var stats = store.GetStats(1L);

        Assert.Equal("monobank", stats.TopBank);
        Assert.Equal(2, stats.TopBankCount);
    }

    [Fact]
    public void GetByEntryNo_OnlyReturnsRowsForOwner()
    {
        var store = CreateStore();
        var no = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        Assert.NotNull(store.GetByEntryNo(1L, no));
        Assert.Null(store.GetByEntryNo(2L, no));
    }

    [Fact]
    public void GetStats_FuturePeriodFilter_ReturnsZero()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        var stats = store.GetStats(1L, DateTime.UtcNow.AddDays(1), null);
        Assert.Equal(0, stats.TotalCount);
    }

    [Fact]
    public void GetStats_LongUserId_RoundTripsCorrectly()
    {
        var store = CreateStore();
        store.Append(long.MaxValue, "@maxuser", "admin", Forward("eur", 100m, 4000m, 300m));

        var stats = store.GetStats(long.MaxValue);
        Assert.Equal(1, stats.TotalCount);
    }

    [Fact]
    public void GetStats_PerUserIsolation_NoLeakBetweenUsers()
    {
        var store = CreateStore();
        store.Append(1L, "@a", "user", Forward("eur", 100m, 4000m, 300m));
        store.Append(2L, "@b", "user", Forward("usd", 200m, 8000m, 500m));

        var s1 = store.GetStats(1L);
        var s2 = store.GetStats(2L);

        Assert.Equal(100m, s1.SoldByCurrency["eur"].Foreign);
        Assert.False(s1.SoldByCurrency.ContainsKey("usd"));
        Assert.Equal(200m, s2.SoldByCurrency["usd"].Foreign);
        Assert.False(s2.SoldByCurrency.ContainsKey("eur"));
    }

    [Fact]
    public void GetStats_PeriodBoundaryInclusiveOnSince_ExclusiveOnUntil()
    {
        var store = CreateStore();
        var now = DateTime.UtcNow;
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        var insideOpen = store.GetStats(1L, sinceUtc: now.AddSeconds(-5), untilUtc: null);
        Assert.Equal(1, insideOpen.TotalCount);

        var afterEnd = store.GetStats(1L, sinceUtc: now.AddSeconds(-5), untilUtc: now.AddSeconds(-1));
        Assert.Equal(0, afterEnd.TotalCount);
    }

    [Fact]
    public void Clear_DoesNotAffectOtherUsers()
    {
        var store = CreateStore();
        store.Append(1L, "@a", "user", Forward("eur", 100m, 4000m, 300m));
        store.Append(2L, "@b", "user", Forward("eur", 50m, 2000m, 150m));

        store.Clear(1L);

        Assert.Equal(0, store.Count(1L));
        Assert.Equal(1, store.Count(2L));
    }

    [Fact]
    public void GetPage_OffsetBeyondEnd_ReturnsEmpty()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        Assert.Empty(store.GetPage(1L, offset: 10, take: 5));
    }

    [Fact]
    public void GetPage_NegativeOffset_TreatedAsZero()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        var page = store.GetPage(1L, offset: -3, take: 5);
        Assert.Single(page);
    }

    [Fact]
    public void GetPage_TakeZero_ReturnsEmpty()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        Assert.Empty(store.GetPage(1L, offset: 0, take: 0));
    }

    [Fact]
    public void Concurrent_AppendsFromDifferentUsers_AllPersisted()
    {
        var store = CreateStore();

        Parallel.For(0, 50, i =>
        {
            store.Append(userId: i + 1, "@op", "user", Forward("eur", 10m + i, 400m + i, 30m));
        });

        for (var i = 0; i < 50; i++)
            Assert.Equal(1, store.Count(i + 1));
    }

    [Fact]
    public void GetStats_TopCurrencyAndMaxTrade()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));
        store.Append(1L, "@op", "user", Forward("usd", 250m, 10000m, 800m));
        store.Append(1L, "@op", "user", Forward("eur", 50m, 2000m, 150m));

        var stats = store.GetStats(1L);

        Assert.Equal("usd", stats.TopCurrency);
        Assert.Equal(10000m, stats.MaxTradeUah);
        Assert.Equal("usd", stats.MaxTradeFromCurrency);
        Assert.Equal(250m, stats.MaxTradeFromAmount);
    }

    [Fact]
    public void GetStats_BoughtVsSold_TracksDirection()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Reverse("eur", 4000m, 100m, 308m));
        store.Append(1L, "@op", "user", Forward("usd", 200m, 8000m, 616m));

        var stats = store.GetStats(1L);

        Assert.Equal(100m, stats.BoughtByCurrency["eur"].Foreign);
        Assert.Equal(4000m, stats.BoughtByCurrency["eur"].Uah);
        Assert.False(stats.BoughtByCurrency.ContainsKey("usd"));

        Assert.Equal(200m, stats.SoldByCurrency["usd"].Foreign);
        Assert.Equal(8000m, stats.SoldByCurrency["usd"].Uah);
        Assert.False(stats.SoldByCurrency.ContainsKey("eur"));
    }

    [Fact]
    public void GetStats_CrossTrade_AddsToBothDirectionsWithZeroUah()
    {
        var store = CreateStore();
        var cross = new ConvertResult
        {
            From = "EUR",
            To = "USD",
            FromAmount = 100m,
            ToAmount = 110m,
            OfficialRate = 1m,
            EffectiveRate = 1m,
            MarginPercent = 5m,
            ProfitUah = 50m,
            ProfitEur = null,
            Bank = "monobank",
            IsStale = false,
            CalculatedAt = DateTime.UtcNow.ToString("o"),
            RateAgeSec = 0,
        };
        store.Append(1L, "@op", "user", cross);

        var stats = store.GetStats(1L);

        Assert.Equal(110m, stats.BoughtByCurrency["usd"].Foreign);
        Assert.Equal(0m, stats.BoughtByCurrency["usd"].Uah);
        Assert.Equal(100m, stats.SoldByCurrency["eur"].Foreign);
        Assert.Equal(0m, stats.SoldByCurrency["eur"].Uah);
    }

    [Fact]
    public void GetStats_TopCurrency_PicksLargestByUahSum()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Reverse("pln", 5000m, 500m, 385m));
        store.Append(1L, "@op", "user", Reverse("eur", 4000m, 100m, 308m));
        store.Append(1L, "@op", "user", Reverse("usd", 8000m, 200m, 616m));

        var stats = store.GetStats(1L);

        Assert.Equal("usd", stats.TopCurrency);
    }

    [Fact]
    public void Delete_RemovesEntryFromOwner()
    {
        var store = CreateStore();
        var id = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        Assert.True(store.Delete(1L, id));
        Assert.Empty(store.GetPage(1L, 0, 10));
        Assert.Equal(0, store.Count(1L));
    }

    [Fact]
    public void Delete_OtherUsersEntry_ReturnsFalse()
    {
        var store = CreateStore();
        var id = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        Assert.False(store.Delete(2L, id));
        Assert.Equal(1, store.Count(1L));
    }

    [Fact]
    public void Delete_NonExistentEntry_ReturnsFalse()
    {
        var store = CreateStore();

        Assert.False(store.Delete(1L, 999L));
    }
}
