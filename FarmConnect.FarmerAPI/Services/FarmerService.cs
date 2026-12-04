using FarmConnect.FarmerAPI.Data;
using FarmConnect.FarmerAPI.Dtos;
namespace FarmConnect.FarmerAPI.Services;

public interface IFarmerService
{
    Task<FarmerProfileDto> GetFarmerAsync(string userId);
    Task<FarmerProfileDto> UpdateFarmerAsync(string userId, UpdateFarmerProfileDto dto);
    Task<BuyerProfileDto> GetBuyerAsync(string userId);
    Task<BuyerProfileDto> UpdateBuyerAsync(string userId, UpdateBuyerProfileDto dto);
}

public class FarmerService(FarmerDbContext db) : IFarmerService
{
    public Task<FarmerProfileDto> GetFarmerAsync(string id) =>
        db.FarmerProfiles.AsNoTracking().Where(p => p.UserId == id)
          .Select(p => new FarmerProfileDto { UserId = p.UserId, FullName = p.User.FullName, Email = p.User.Email, Phone = p.User.PhoneNumber, FarmName = p.FarmName, Location = p.Location })
          .FirstOrDefaultAsync();

    public async Task<FarmerProfileDto> UpdateFarmerAsync(string id, UpdateFarmerProfileDto dto)
    {
        var p = await db.FarmerProfiles.FirstOrDefaultAsync(x => x.UserId == id);   // always the caller's own row
        if (p == null) return null;
        p.FarmName = dto.FarmName.Trim();
        p.Location = dto.Location.Trim();
        await db.SaveChangesAsync();
        return await GetFarmerAsync(id);
    }

    public Task<BuyerProfileDto> GetBuyerAsync(string id) =>
        db.BuyerProfiles.AsNoTracking().Where(p => p.UserId == id)
          .Select(p => new BuyerProfileDto { UserId = p.UserId, FullName = p.User.FullName, Email = p.User.Email, Phone = p.User.PhoneNumber, Address = p.Address })
          .FirstOrDefaultAsync();

    public async Task<BuyerProfileDto> UpdateBuyerAsync(string id, UpdateBuyerProfileDto dto)
    {
        var p = await db.BuyerProfiles.FirstOrDefaultAsync(x => x.UserId == id);
        if (p == null) return null;
        p.Address = dto.Address.Trim();
        await db.SaveChangesAsync();
        return await GetBuyerAsync(id);
    }
}
