namespace RechLee.Application.DTOs.Admin;

/// <summary>
/// Yönetim paneli için sistem geneli istatistik özeti.
/// </summary>
public sealed record AdminOverviewDto(
    int TotalUsers,
    int TotalPosts,
    int TotalReelsVideos,
    int TotalPhotos,
    int TotalComments,
    int TotalLikes,
    int TotalFollows);
