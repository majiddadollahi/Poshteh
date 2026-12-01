namespace Poshteh.Identities.Application.Dtos;

/// <summary>Accesses grouped by the contributor (source) that declared them; manual entries use an empty source.</summary>
internal sealed record AccessSourceNodeDto(string Source, IReadOnlyList<AccessDto> Accesses);
