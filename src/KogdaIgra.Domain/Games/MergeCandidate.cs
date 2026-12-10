namespace KogdaIgra.Domain.Games;

/// <summary>Кандидат на слияние: одно название у нескольких опубликованных игр (<c>get_merge_candidates</c>).</summary>
public sealed record MergeCandidate(string Name, int GameCount);
