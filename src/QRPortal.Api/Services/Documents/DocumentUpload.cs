using QRPortal.Api.Exceptions;

namespace QRPortal.Api.Services.Documents;

/// <summary>One validated upload into a document folder of a QR code. The controller has already checked access, folder, size and type.</summary>
public sealed record DocumentUploadRequest(long PanelId, int FolderTypeId, string Title, string? ChangeNote, bool VisibleToCustomer,
    string FileName, string ContentType, long Length, Stream Content);

public sealed record DocumentUploadResult(int DocumentId, int VersionNo);

/// <summary>
/// Stores an uploaded document: file storage, Document / DocumentVersion rows, the QrDocumentMap link, new version when the title
/// already exists in the folder, audit entry. The contract is fixed so the API and the screen are finished; this is the one piece
/// still to build, after the QR generation mechanism.
/// </summary>
public interface IDocumentUploadService
{
    Task<DocumentUploadResult> UploadAsync(DocumentUploadRequest request, CancellationToken ct);
}

/// <summary>Placeholder registration until document storage exists: answers 501 with a clear message instead of pretending to save.</summary>
public sealed class NotImplementedDocumentUploadService : IDocumentUploadService
{
    public Task<DocumentUploadResult> UploadAsync(DocumentUploadRequest request, CancellationToken ct) =>
        throw new AppException("Document upload is not available yet: document storage has not been built. Nothing was saved.", StatusCodes.Status501NotImplemented);
}
