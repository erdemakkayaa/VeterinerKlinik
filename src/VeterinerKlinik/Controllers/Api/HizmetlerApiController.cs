using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Dtos;

namespace VeterinerKlinik.Controllers.Api;

[ApiController]
[Route("api/hizmetler")]
[Produces("application/json")]
public class HizmetlerApiController : ControllerBase
{
    private readonly UygulamaDbContext _db;

    public HizmetlerApiController(UygulamaDbContext db)
    {
        _db = db;
    }

    // GET api/hizmetler?maksUcret=500
    [HttpGet]
    public async Task<ActionResult<List<HizmetDto>>> Listele(decimal? maksUcret)
    {
        var sorgu = _db.Hizmetler.AsNoTracking();
        if (maksUcret is not null)
            sorgu = sorgu.Where(h => h.Ucret <= maksUcret);
        return Ok(await sorgu.OrderBy(h => h.Ad).Select(h => new HizmetDto(h.Id, h.Ad, h.SureDakika, h.Ucret)).ToListAsync());
    }
}
