using FarmConnect.ProduceAPI.Data;
using FarmConnect.ProduceAPI.Dtos;
using FarmConnect.ProduceAPI.Models;
namespace FarmConnect.ProduceAPI.Services;

public interface IListingService
{
    Task<PagedResult<ListingDto>> SearchAsync(ListingQuery q);
    Task<ListingDto> GetAsync(int id);
    Task<List<ListingDto>> GetMineAsync(string farmerId);
    Task<Result<ListingDto>> CreateAsync(string farmerId, string farmerName, CreateListingDto dto);
    Task<Result<ListingDto>> UpdateAsync(string farmerId, int id, UpdateListingDto dto);
    Task<List<Produce>> GetProduceAsync();
}

public class ListingService(ProduceDbContext db) : IListingService
{
    public Task<List<Produce>> GetProduceAsync() => db.ProduceItems.AsNoTracking().OrderBy(p => p.Name).ToListAsync();

    public async Task<PagedResult<ListingDto>> SearchAsync(ListingQuery q)
    {
        IQueryable<Listing> qry = db.Listings.AsNoTracking().Include(l => l.Produce)
            .Where(l => l.Status == ListingStatus.Active && l.QuantityAvailable > 0);
        if (!string.IsNullOrWhiteSpace(q.Q)) qry = qry.Where(l => l.Produce.Name.Contains(q.Q) || (l.Variety != null && l.Variety.Contains(q.Q)));
        if (!string.IsNullOrWhiteSpace(q.Grade)) qry = qry.Where(l => l.Grade == q.Grade);
        if (!string.IsNullOrWhiteSpace(q.Location)) qry = qry.Where(l => l.Location.Contains(q.Location));
        if (q.MinPrice.HasValue) qry = qry.Where(l => l.PricePerUnit >= q.MinPrice.Value);
        if (q.MaxPrice.HasValue) qry = qry.Where(l => l.PricePerUnit <= q.MaxPrice.Value);
        var total = await qry.CountAsync();
        qry = q.Sort switch
        {
            "low" => qry.OrderBy(l => l.PricePerUnit),
            "high" => qry.OrderByDescending(l => l.PricePerUnit),
            _ => qry.OrderByDescending(l => l.CreatedAt)
        };
        var page = Math.Max(q.Page, 1);
        var size = Math.Clamp(q.PageSize, 1, 100);
        var items = await qry.Skip((page - 1) * size).Take(size).ToListAsync();
        return new PagedResult<ListingDto> { Total = total, Page = page, PageSize = size, Items = items.Select(x => Mapper.ToDto(x)).ToList() };
    }

    public async Task<ListingDto> GetAsync(int id)
    {
        var l = await db.Listings.AsNoTracking().Include(x => x.Produce).FirstOrDefaultAsync(x => x.Id == id);
        return l == null ? null : Mapper.ToDto(l);
    }

    public async Task<List<ListingDto>> GetMineAsync(string farmerId)
    {
        var list = await db.Listings.AsNoTracking().Include(x => x.Produce).Where(x => x.FarmerId == farmerId).OrderByDescending(x => x.CreatedAt).ToListAsync();
        return list.Select(x => Mapper.ToDto(x)).ToList();
    }

    public async Task<Result<ListingDto>> CreateAsync(string farmerId, string farmerName, CreateListingDto d)
    {
        if (!await db.ProduceItems.AnyAsync(p => p.ProduceId == d.ProduceId))
            return Result<ListingDto>.Fail(400, "Unknown produceId. Call GET /api/produce to see valid ids.");
        if (d.MinOrderQty > d.QuantityAvailable)
            return Result<ListingDto>.Fail(400, "Minimum order quantity cannot exceed the quantity available.");

        var l = new Listing
        {
            FarmerId = farmerId, FarmerName = farmerName, ProduceId = d.ProduceId, Variety = d.Variety?.Trim(), Grade = d.Grade,
            QuantityAvailable = d.QuantityAvailable, Unit = d.Unit, MinOrderQty = d.MinOrderQty, PricePerUnit = d.PricePerUnit,
            HarvestDate = (d.HarvestDate ?? DateTime.Today).Date, Description = d.Description?.Trim(), Location = d.Location.Trim()
        };
        if (d.IsBiddingEnabled)
        {
            if (!d.StartingBidPrice.HasValue || d.StartingBidPrice <= 0)
                return Result<ListingDto>.Fail(400, "startingBidPrice is required when bidding is enabled.");
            if (d.MinimumBidPrice.HasValue && d.MinimumBidPrice < d.StartingBidPrice)
                return Result<ListingDto>.Fail(400, "minimumBidPrice cannot be lower than startingBidPrice.");
            l.IsBiddingEnabled = true;
            l.StartingBidPrice = Math.Round(d.StartingBidPrice.Value, 2);
            l.MinimumBidPrice = d.MinimumBidPrice.HasValue ? Math.Round(d.MinimumBidPrice.Value, 2) : null;
            l.BiddingStartAt = DateTime.UtcNow;
            l.BiddingEndAt = DateTime.UtcNow.AddHours(d.BiddingDurationHours ?? 24);
        }
        db.Listings.Add(l);
        await db.SaveChangesAsync();
        return Result<ListingDto>.Success(await GetAsync(l.Id), 201);
    }

    public async Task<Result<ListingDto>> UpdateAsync(string farmerId, int id, UpdateListingDto d)
    {
        var l = await db.Listings.FirstOrDefaultAsync(x => x.Id == id);
        if (l == null) return Result<ListingDto>.Fail(404, "Listing not found.");
        if (l.FarmerId != farmerId) return Result<ListingDto>.Fail(403, "You can only change your own listings.");
        if (d.PricePerUnit.HasValue) l.PricePerUnit = d.PricePerUnit.Value;
        if (d.QuantityAvailable.HasValue) l.QuantityAvailable = d.QuantityAvailable.Value;
        if (d.MinOrderQty.HasValue) l.MinOrderQty = d.MinOrderQty.Value;
        if (d.Description != null) l.Description = d.Description.Trim();
        if (l.MinOrderQty > l.QuantityAvailable) return Result<ListingDto>.Fail(400, "Minimum order quantity cannot exceed the quantity available.");
        if (l.QuantityAvailable > 0 && l.Status == ListingStatus.SoldOut) l.Status = ListingStatus.Active;
        await db.SaveChangesAsync();
        return Result<ListingDto>.Success(await GetAsync(id));
    }
}
