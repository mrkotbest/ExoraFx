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
    public void Append_NewEntry_StoredAsDraftWithReturnedId()
    {
        var store = CreateStore();
        var id = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        Assert.True(id > 0);
        var page = store.GetPage(1L, 0, 10);
        Assert.Single(page);
        Assert.Equal(id, page[0].Id);
        Assert.Equal(HistoryState.Draft, page[0].State);
    }

    [Fact]
    public void ToggleState_FromDraftToDoneAndBack()
    {
        var store = CreateStore();
        var id = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        Assert.Equal(HistoryState.Done, store.ToggleState(1L, id));
        Assert.Equal(HistoryState.Done, store.GetPage(1L, 0, 10)[0].State);

        Assert.Equal(HistoryState.Draft, store.ToggleState(1L, id));
        Assert.Equal(HistoryState.Draft, store.GetPage(1L, 0, 10)[0].State);
    }

    [Fact]
    public void ToggleState_OtherUsersEntry_ReturnsNull()
    {
        var store = CreateStore();
        var id = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        Assert.Null(store.ToggleState(2L, id));
        Assert.Equal(HistoryState.Draft, store.GetPage(1L, 0, 10)[0].State);
    }

    [Fact]
    public void GetStats_AllDrafts_StillAggregates()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));
        store.Append(1L, "@op", "user", Forward("usd", 50m, 2000m, 150m));

        var stats = store.GetStats(1L);

        Assert.Equal(2, stats.TotalCount);
        Assert.Equal(0, stats.DoneCount);
        Assert.Equal(2, stats.DraftCount);
        Assert.Equal(100m, stats.SoldByCurrency["eur"].Foreign);
        Assert.Equal(4000m, stats.SoldByCurrency["eur"].Uah);
        Assert.Equal(50m, stats.SoldByCurrency["usd"].Foreign);
        Assert.Equal(2000m, stats.SoldByCurrency["usd"].Uah);
        Assert.Empty(stats.BoughtByCurrency);
        Assert.Equal(0m, stats.ProfitUahDone);
        Assert.Equal(450m, stats.ProfitUahDraft);
        Assert.Equal(450m, stats.ProfitUahTotal);
    }

    [Fact]
    public void GetStats_SplitsProfitByState()
    {
        var store = CreateStore();
        var idEur = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m, profitEur: 7.5m));
        var idUsd = store.Append(1L, "@op", "user", Forward("usd", 50m, 2000m, 150m));
        store.Append(1L, "@op", "user", Forward("eur", 999m, 39960m, 3000m));

        store.ToggleState(1L, idEur);
        store.ToggleState(1L, idUsd);

        var stats = store.GetStats(1L);

        Assert.Equal(3, stats.TotalCount);
        Assert.Equal(2, stats.DoneCount);
        Assert.Equal(1, stats.DraftCount);
        Assert.Equal(1099m, stats.SoldByCurrency["eur"].Foreign);
        Assert.Equal(43960m, stats.SoldByCurrency["eur"].Uah);
        Assert.Equal(50m, stats.SoldByCurrency["usd"].Foreign);
        Assert.Equal(2000m, stats.SoldByCurrency["usd"].Uah);
        Assert.Empty(stats.BoughtByCurrency);
        Assert.Equal(450m, stats.ProfitUahDone);
        Assert.Equal(3000m, stats.ProfitUahDraft);
        Assert.Equal(3450m, stats.ProfitUahTotal);
        Assert.Equal(7.5m, stats.ProfitEurDone);
        Assert.Equal(0m, stats.ProfitEurDraft);
        Assert.Equal(7.5m, stats.ProfitEurTotal);
        Assert.Equal("monobank", stats.TopBank);
        Assert.Equal(3, stats.TopBankCount);
    }

    [Fact]
    public void GetStats_AllDone_DraftBucketIsZero()
    {
        var store = CreateStore();
        var id1 = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m, profitEur: 7.5m));
        var id2 = store.Append(1L, "@op", "user", Forward("usd", 50m, 2000m, 150m));
        store.ToggleState(1L, id1);
        store.ToggleState(1L, id2);

        var stats = store.GetStats(1L);

        Assert.Equal(450m, stats.ProfitUahDone);
        Assert.Equal(0m, stats.ProfitUahDraft);
        Assert.Equal(450m, stats.ProfitUahTotal);
        Assert.Equal(7.5m, stats.ProfitEurDone);
        Assert.Equal(0m, stats.ProfitEurDraft);
        Assert.Equal(7.5m, stats.ProfitEurTotal);
    }

    [Fact]
    public void GetStats_ToggleMovesProfitBetweenBuckets()
    {
        var store = CreateStore();
        var id = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m, profitEur: 7.5m));

        var before = store.GetStats(1L);
        Assert.Equal(0m, before.ProfitUahDone);
        Assert.Equal(300m, before.ProfitUahDraft);
        Assert.Equal(300m, before.ProfitUahTotal);
        Assert.Equal(0m, before.ProfitEurDone);
        Assert.Equal(7.5m, before.ProfitEurDraft);
        Assert.Equal(7.5m, before.ProfitEurTotal);

        store.ToggleState(1L, id);
        var after = store.GetStats(1L);

        Assert.Equal(300m, after.ProfitUahDone);
        Assert.Equal(0m, after.ProfitUahDraft);
        Assert.Equal(300m, after.ProfitUahTotal);
        Assert.Equal(7.5m, after.ProfitEurDone);
        Assert.Equal(0m, after.ProfitEurDraft);
        Assert.Equal(7.5m, after.ProfitEurTotal);
    }

    [Fact]
    public void GetStats_EmptyResult_AllProfitFieldsZero()
    {
        var store = CreateStore();

        var stats = store.GetStats(1L);

        Assert.Equal(0, stats.TotalCount);
        Assert.Equal(0m, stats.ProfitUahDone);
        Assert.Equal(0m, stats.ProfitUahDraft);
        Assert.Equal(0m, stats.ProfitUahTotal);
        Assert.Equal(0m, stats.ProfitEurDone);
        Assert.Equal(0m, stats.ProfitEurDraft);
        Assert.Equal(0m, stats.ProfitEurTotal);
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
    public void GetPage_OldRowsMigrated_DefaultsToDraft()
    {
        var store = CreateStore();
        store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        var page = store.GetPage(1L, 0, 10);

        Assert.Equal(HistoryState.Draft, page[0].State);
    }

    [Fact]
    public void GetById_OnlyReturnsRowsForOwner()
    {
        var store = CreateStore();
        var id = store.Append(1L, "@op", "user", Forward("eur", 100m, 4000m, 300m));

        Assert.NotNull(store.GetById(1L, id));
        Assert.Null(store.GetById(2L, id));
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
}
