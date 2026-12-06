using System.Globalization;
using SocialNetwork.Application.Common.Exceptions;

namespace SocialNetwork.Application.Common.Pagination;

/// <summary>
/// Непрозорий курсор сторінки: час + Id останнього елемента.
/// Лише часу недостатньо — елементи з однаковим часом губилися б на межі сторінок.
/// Той самий формат, що й у PostCursor/CommentCursor (їх можна перевести на цей клас).
/// </summary>
public static class TimeIdCursor
{
    public static string Encode(DateTime time, Guid id) =>
        $"{time.Ticks.ToString(CultureInfo.InvariantCulture)}_{id:N}";

    public static (DateTime Time, Guid Id)? Decode(string? cursor)
    {
        if (cursor is null)
        {
            return null;
        }

        var parts = cursor.Split('_', 2);
        if (parts.Length == 2
            && long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            && ticks <= DateTime.MaxValue.Ticks
            && Guid.TryParse(parts[1], out var id))
        {
            return (new DateTime(ticks, DateTimeKind.Utc), id);
        }

        throw new BadRequestException("Некоректний курсор сторінки.");
    }
}
