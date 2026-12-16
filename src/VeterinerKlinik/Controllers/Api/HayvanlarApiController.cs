using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Dtos;
using VeterinerKlinik.Services;

namespace VeterinerKlinik.Controllers.Api;

[ApiController]
[Route("api/hayvanlar")]
[Produces("application/json")]
[Authorize]
public class HayvanlarApiController : ControllerBase
{
    private readonly ErisimServisi _erisim;

    public HayvanlarApiController(ErisimServisi erisim)
    {
        _erisim = erisim;
    }

    // GET api/hayvanlar/3/asilar
    // Evcil hayvanin asi gecmisi ve yaklasan asilari (sahibi, Veteriner veya Admin)
    [HttpGet("{id:int}/asilar")]
    public async Task<ActionResult<AsiGecmisiDto>> AsiGecmisi(int id)
    {
        var hayvan = await _erisim.GorulebilirHayvanlar(User)
            .AsNoTracking()
            .Include(h => h.AsiKayitlari)
            .FirstOrDefaultAsync(h => h.Id == id);

        // Baskasinin hayvani da "bulunamadi" doner; boylece var olup olmadigi bile sizmaz
        if (hayvan is null)
            return NotFound(new HataDto($"{id} numaralı evcil hayvan bulunamadı."));

        return Ok(AsiTakvimi.Olustur(hayvan));
    }
}
