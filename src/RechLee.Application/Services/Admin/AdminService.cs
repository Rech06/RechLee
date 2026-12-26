using RechLee.Application.Abstractions.Identity;
using RechLee.Application.Abstractions.Persistence;
using RechLee.Application.Common.Exceptions;
using RechLee.Application.DTOs.Admin;
using RechLee.Domain.Entities;

namespace RechLee.Application.Services.Admin;

/// <summary>
/// Yönetici rolü doğrulamalı platform özeti ve moderasyon silme işlemlerini yürütür.
/// </summary>
public sealed class AdminService : IAdminService
{
    private const string AdminRoleName = "Admin";

    private readonly ICurrentUserService _currentUserService;
    private readonly IAdminReadRepository _adminReadRepository;
    private readonly IGenericRepository<Post> _postRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AdminService(
        ICurrentUserService currentUserService,
        IAdminReadRepository adminReadRepository,
        IGenericRepository<Post> postRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUserService = currentUserService;
        _adminReadRepository = adminReadRepository;
        _postRepository = postRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<AdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        EnsureAdminAccess();
        return await _adminReadRepository.GetOverviewAsync(cancellationToken);
    }

    public async Task DeletePostAsync(
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        EnsureAdminAccess();

        var post = await _postRepository.GetByIdForUpdateAsync(postId, cancellationToken)
            ?? throw new NotFoundException("Gönderi bulunamadı.", "POST_NOT_FOUND");

        post.SoftDelete(DateTimeOffset.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private void EnsureAdminAccess()
    {
        if (!_currentUserService.IsAuthenticated || _currentUserService.UserId is null)
        {
            throw new UnauthorizedAccessException("Oturum açmanız gerekiyor.");
        }

        if (!_currentUserService.IsInRole(AdminRoleName))
        {
            throw new ForbiddenException("Bu işlem için yönetici yetkisi gereklidir.", "ADMIN_REQUIRED");
        }
    }
}
