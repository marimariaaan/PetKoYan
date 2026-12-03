using PetKoYan.Models.Dtos;

namespace PetKoYan.Services.Contracts;

public interface IGeocodingService
{
    Task<GeocodeResult?> LookupAddressAsync(string address, CancellationToken ct = default);
}
