using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinik.Dtos;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers.Api;

[ApiController]
[Route("api/raporlar")]
[Produces("application/json")]
[Authorize(Roles = Roller.Admin)]
public class RaporlarApiController : ControllerBase
{
    private readonly RaporServisi _rapor;

    public RaporlarApiController(RaporServisi rapor)
    {
        _rapor = rapor;
    }

    // GET api/raporlar/hizmetler?baslangic=2026-12-01&bitis=2026-12-31
    // Hizmet turune gore randevu sayisi ve ciro (yalnizca Admin)
    [HttpGet("hizmetler")]
    public async Task<ActionResult<CiroRaporuDto>> HizmetRaporu(DateOnly? baslangic, DateOnly? bitis)
    {
        if (baslangic is not null && bitis is not null && bitis < baslangic)
            return BadRequest(new HataDto("bitis, baslangic tarihinden önce olamaz."));
        return Ok(await _rapor.HizmetCiroRaporuAsync(baslangic, bitis));
    }
}
