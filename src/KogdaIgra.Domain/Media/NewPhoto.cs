using KogdaIgra.Domain.Authors;

namespace KogdaIgra.Domain.Media;

/// <summary>Фото- или видеоотчёт, которого ещё нет в базе.</summary>
public sealed record NewPhoto(
    KogdaIgraIdentification GameId,
    ContentAuthor Author,
    MediaLink Link,
    string? Comment,
    bool IsModeratorChoice);
