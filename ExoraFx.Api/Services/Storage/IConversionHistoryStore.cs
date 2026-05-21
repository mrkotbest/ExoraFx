using ExoraFx.Api.Models;

namespace ExoraFx.Api.Services.Storage;

public interface IConversionHistoryStore
{
    long Append(long userId, string? userName, string userRole, ConvertResult result);

    IReadOnlyList<HistoryEntry> GetPage(long userId, int offset, int take);

    int Count(long userId);

    bool Delete(long userId, long entryNo);

    HistoryEntry? GetByEntryNo(long userId, long entryNo);

    HistoryStats GetStats(long userId, DateTime? sinceUtc = null, DateTime? untilUtc = null);

    void Clear(long userId);
}
