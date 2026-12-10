using KogdaIgra.Domain.Authors;

namespace KogdaIgra.Domain.Media;

/// <summary>Фото- или видеоотчёт к игре (<c>ki_photo</c>).</summary>
/// <param name="IsModeratorChoice"><c>photo_good_flag</c>: «Выбор модератора», показывается первым блоком.</param>
public sealed record Photo(
    PhotoIdentification Id,
    KogdaIgraIdentification GameId,
    ContentAuthor Author,
    MediaLink Link,
    string? Comment,
    bool IsModeratorChoice);
