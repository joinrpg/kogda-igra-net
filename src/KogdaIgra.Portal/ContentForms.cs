using JoinRpg.Common.PrimitiveTypes;
using KogdaIgra.Domain.Authors;
using KogdaIgra.Domain.Games;
using KogdaIgra.Domain.Ids;
using KogdaIgra.Domain.Journal;
using KogdaIgra.Domain.Media;
using KogdaIgra.Domain.Repositories;
using KogdaIgra.Domain.Reviews;
using KogdaIgra.Domain.Users;
using KogdaIgra.Portal.Auth;

namespace KogdaIgra.Portal;

/// <summary>
/// Формы фото и рецензий: POST на <c>edit/photo/index.php</c>, действия <c>*_review</c> на
/// <c>edit/game/index.php</c> и привязка автора <c>edit/problems/update-author/</c>.
/// </summary>
/// <remarks>Про отсутствие antiforgery-токена — <see cref="UserAdminEndpoints"/>.</remarks>
internal static class ContentForms
{
    public const string PhotoAddress = "/edit/photo";

    public const string LinkAuthorAddress = "/edit/problems/update-author";

    public const int MaxUriLength = 300;

    public const int MaxAuthorLength = 100;

    public const int MaxCommentLength = 200;

    public static void MapContentForms(this WebApplication app)
    {
        // Страницы Blazor принимают и POST, поэтому обработчикам форм нужен приоритет.
        _ = app.MapPost(PhotoAddress, SavePhoto).WithOrder(-1);
        _ = app.MapPost("/edit/game", EditReviews).WithOrder(-1).RequireAuthorization(nameof(Privilege.EditGames));
        _ = app.MapPost(LinkAuthorAddress, LinkAuthor).WithOrder(-1).RequireAuthorization(nameof(Privilege.EditGames));
    }

    /// <summary>
    /// Права на само фото проверяются здесь: PHP при сохранении их не смотрит, и доверенный фотограф может
    /// переписать чужое.
    /// </summary>
    private static async Task<IResult> SavePhoto(
        HttpRequest request,
        CurrentUser currentUser,
        IPhotoRepository photos,
        IGameRepository games,
        IUserRepository users,
        CancellationToken ct)
    {
        var viewer = await currentUser.GetViewer();
        if (viewer.UserId is not { } userId || !viewer.CanAddPhotos)
        {
            return Results.Redirect("/");
        }

        var actor = new Actor.User(userId);
        var form = await ReadForm(request, ct);
        Photo? existing = null;
        if (ParseId(form["id"]) is { } id)
        {
            existing = (await photos.Get(new PhotoIdentification(id), ct))?.Photo;
            if (existing is null || !viewer.CanEdit(existing))
            {
                return Results.Redirect("/");
            }
        }

        switch ($"{form["action"]}")
        {
            case "delete" when existing is not null:
                await photos.Delete(existing.Id, actor, ct);
                return Results.Redirect($"/game/{existing.GameId.Value}/");
            case "save":
                break;
            default:
                return Results.Redirect("/");
        }

        var isModerator = viewer.Has(Privilege.Photo);
        var author = isModerator ? await FindAuthor(form["author_lj"], form["photo_author"], users, ct) : userId;
        var uri = ReadText(form["photo_uri"]);
        var comment = ReadText(form["photo_comment"]);
        if (author is null || uri is null)
        {
            return Invalid($"Укажите автора (до {MaxAuthorLength} знаков) и ссылку на фото или видео.");
        }

        if (uri.Length > MaxUriLength || comment?.Length > MaxCommentLength)
        {
            return Invalid($"Ссылка — до {MaxUriLength} знаков, комментарий — до {MaxCommentLength}.");
        }

        var isModeratorChoice = isModerator ? form["photo_good_flag"] == "1" : existing?.IsModeratorChoice ?? false;
        if (existing is not null)
        {
            await photos.Update(
                existing with { Author = author.Value, Link = MediaLink.Parse(uri), Comment = comment, IsModeratorChoice = isModeratorChoice },
                actor,
                ct);
            return Results.Redirect($"{PhotoAddress}/?id={existing.Id.Value}");
        }

        if (await FindGame(form["game_id"], games, ct) is not { } gameId)
        {
            return Results.Redirect("/");
        }

        var added = await photos.Add(new NewPhoto(gameId, author.Value, MediaLink.Parse(uri), comment, isModeratorChoice), actor, ct);
        return Results.Redirect($"{PhotoAddress}/?id={added.Value}");
    }

    /// <summary>Рецензии правятся на странице игры; остальные её действия — вместе с самой формой (#93).</summary>
    private static async Task<IResult> EditReviews(
        HttpRequest request,
        CurrentUser currentUser,
        IReviewRepository reviews,
        IGameRepository games,
        IUserRepository users,
        CancellationToken ct)
    {
        var actor = new Actor.User((await currentUser.GetViewer()).UserId!);
        var form = await ReadForm(request, ct);
        var action = $"{form["action"]}";
        if (action is not ("add_review" or "delete_review" or "restore_review") || await FindGame(form["id"], games, ct) is not { } gameId)
        {
            return Results.NotFound();
        }

        if (action == "add_review")
        {
            var author = await FindAuthor(form["author_lj"], form["author"], users, ct);
            if (author is null || ReadText(form["review_uri"]) is not { } uri || uri.Length > MaxUriLength)
            {
                return Invalid($"Укажите автора (до {MaxAuthorLength} знаков) и ссылку на рецензию (до {MaxUriLength}).");
            }

            _ = await reviews.Add(gameId, author.Value, new ReviewLocation.ExternalLink(uri), actor, ct);
        }
        else if (ParseId(form["review_id"]) is { } reviewId)
        {
            await reviews.SetVisibility(new ReviewIdentification(reviewId), isVisible: action == "restore_review", actor, ct);
        }

        return Results.Redirect($"/edit/game?id={gameId.Value}");
    }

    private static async Task<IResult> LinkAuthor(
        HttpRequest request,
        CurrentUser currentUser,
        IUserRepository users,
        CancellationToken ct)
    {
        var form = await ReadForm(request, ct);
        // Имя автора — ключ поиска: пробелы по краям, которые есть в базе, обрезать нельзя.
        var author = $"{form["author"]}".Replace("\0", "");
        if (string.IsNullOrWhiteSpace(author) || ReadText(form["username"]) is not { } username)
        {
            return Results.Redirect("/");
        }

        var user = await users.FindByName(username, ct);
        if (user is not null)
        {
            var actor = new Actor.User((await currentUser.GetViewer()).UserId!);
            await users.LinkAuthor(new AuthorName(author), user.Id, actor, ct);
        }

        return Results.Redirect(
            $"{LinkAuthorAddress}/?author={Uri.EscapeDataString(author)}&result={(user is null ? "unknown-user" : "done")}");
    }

    /// <summary>
    /// Автор из пары полей «ЖЖ» и «имя, если нет ЖЖ». Имя без учётки остаётся текстом: заглушек порт не заводит.
    /// </summary>
    private static async Task<ContentAuthor?> FindAuthor(string? username, string? name, IUserRepository users, CancellationToken ct)
    {
        if (ReadText(username) is { } knownName)
        {
            return await users.FindByName(knownName, ct) is { } user ? user.Id : ToAuthorName(knownName);
        }

        return ReadText(name) is { } text ? ToAuthorName(text) : null;
    }

    private static ContentAuthor? ToAuthorName(string name)
    {
        if (name.Length > MaxAuthorLength)
        {
            return null;
        }

        return new AuthorName(name);
    }

    private static async Task<KogdaIgraIdentification?> FindGame(string? id, IGameRepository games, CancellationToken ct)
        => ParseId(id) is { } value && await games.GetGame(new KogdaIgraIdentification(value), ct) is GameLookup<Game>.Found(var game)
            ? game.Id
            : null;

    private static async Task<IFormCollection> ReadForm(HttpRequest request, CancellationToken ct)
        => request.HasFormContentType ? await request.ReadFormAsync(ct) : FormCollection.Empty;

    private static int? ParseId(string? text) => int.TryParse(text, out var id) && id > 0 ? id : null;

    /// <summary>Нулевой символ Postgres в тексте не принимает.</summary>
    private static string? ReadText(string? text)
        => (text ?? "").Replace("\0", "").Trim() is { Length: > 0 } trimmed ? trimmed : null;

    // Обычно до этого не доходит: пустые и длинные поля не отправит сам браузер. Кнопка «Назад» вернёт введённое.
    private static IResult Invalid(string message)
        => Results.Text(message, "text/plain; charset=utf-8", statusCode: StatusCodes.Status400BadRequest);
}
