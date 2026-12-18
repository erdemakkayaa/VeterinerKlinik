using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Mcp;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Veritabani: baglanti cumlesi appsettings.json icindeki "VarsayilanBaglanti"
// Windows'ta SQL Server LocalDB, macOS/Linux'ta (LocalDB olmadigi icin) SQLite dosyasi kullanilir.
// Istenirse appsettings.json'daki "VeritabaniSaglayici" ayari ile secim zorlanabilir ("SqlServer" / "Sqlite").
var saglayici = builder.Configuration["VeritabaniSaglayici"];
var sqliteKullan = saglayici == "Sqlite" || (string.IsNullOrEmpty(saglayici) && !OperatingSystem.IsWindows());
if (sqliteKullan)
{
    var sqliteBaglanti = builder.Configuration.GetConnectionString("SqliteBaglanti") ?? "Data Source=veterinerklinik.db";
    builder.Services.AddDbContext<UygulamaDbContext>(options => options.UseSqlite(sqliteBaglanti));
}
else
{
    var baglanti = builder.Configuration.GetConnectionString("VarsayilanBaglanti")
        ?? throw new InvalidOperationException("VarsayilanBaglanti bulunamadı.");
    builder.Services.AddDbContext<UygulamaDbContext>(options => options.UseSqlServer(baglanti));
}

// Identity: kullanici girisi ve roller (Admin, Veteriner, Uye)
builder.Services.AddIdentity<Kullanici, IdentityRole>(options =>
    {
        // Odevdeki admin sifresi "sau" oldugu icin sifre kurallari gevsetildi
        options.Password.RequiredLength = 3;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<UygulamaDbContext>()
    .AddDefaultTokenProviders();

// Turkce giris sayfalarimiz (HesapController)
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Hesap/Giris";
    options.AccessDeniedPath = "/Hesap/ErisimEngellendi";

    // API ve MCP isteklerinde giris sayfasina yonlendirme yerine 401/403 durum kodu don
    options.Events.OnRedirectToLogin = baglam =>
    {
        if (baglam.Request.Path.StartsWithSegments("/api") || baglam.Request.Path.StartsWithSegments("/mcp"))
            baglam.Response.StatusCode = StatusCodes.Status401Unauthorized;
        else
            baglam.Response.Redirect(baglam.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = baglam =>
    {
        if (baglam.Request.Path.StartsWithSegments("/api") || baglam.Request.Path.StartsWithSegments("/mcp"))
            baglam.Response.StatusCode = StatusCodes.Status403Forbidden;
        else
            baglam.Response.Redirect(baglam.RedirectUri);
        return Task.CompletedTask;
    };
});

// MCP istemcileri icin Bearer anahtar dogrulamasi (anahtar /api/token adresinden alinir)
builder.Services.AddAuthentication().AddBearerToken(IdentityConstants.BearerScheme);

// Servis katmani: MVC, API ve MCP ayni servisleri kullanir
builder.Services.AddScoped<ErisimServisi>();
builder.Services.AddScoped<RandevuServisi>();
builder.Services.AddScoped<RaporServisi>();

// MCP sunucusu: araclar Mcp/KlinikAraclari.cs icinde; /mcp adresinden Streamable HTTP ile sunulur
builder.Services.AddHttpContextAccessor();
builder.Services.AddMcpServer(o => o.ServerInfo = new() { Name = "veteriner-klinik", Version = "1.0.0" })
    .WithHttpTransport(o => o.Stateless = true)
    .WithTools<KlinikAraclari>();

builder.Services.AddControllersWithViews()
    // API'de enum degerleri sayi yerine metin olarak (or. "Bekliyor") yazilir
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

// Turkce kultur; ondalik ayirici nokta (tarayici dogrulamasi ile uyumlu olmasi icin)
var kultur = new CultureInfo("tr-TR");
kultur.NumberFormat.NumberDecimalSeparator = ".";
kultur.NumberFormat.NumberGroupSeparator = ",";
kultur.NumberFormat.CurrencyDecimalSeparator = ".";
kultur.NumberFormat.CurrencyGroupSeparator = ",";
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(kultur),
    SupportedCultures = new[] { kultur },
    SupportedUICultures = new[] { kultur }
});
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// MCP uc noktasi: cerez (tarayici) veya Bearer anahtar ile giris yapmis kullanici gerekir
app.MapMcp("/mcp").RequireAuthorization(new AuthorizationPolicyBuilder(IdentityConstants.ApplicationScheme, IdentityConstants.BearerScheme)
    .RequireAuthenticatedUser()
    .Build());

await VeriTohumlayici.TohumlaAsync(app.Services);

app.Run();
