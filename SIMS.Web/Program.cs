using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.Interfaces;
using SIMS.Application.Services;
using SIMS.Infrastructure.Data;
using SIMS.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);
// 1.Database
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
// 2. 
builder.Services.AddSingleton(_ => AcademicConfigManager.GetInstance());
builder.Services.AddScoped<ICsvImportService, CsvImportService>();
builder.Services.AddScoped<INotificationService, SystemLogNotifier>(); 
builder.Services.AddScoped<IGradingStrategy, StandardWeightedGradingStrategy>();
builder.Services.AddScoped<StudentAdmissionFacade>();
builder.Services.AddScoped<GradebookEvaluator>();
// 3.  Cookie
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddControllersWithViews().AddViewLocalization();
var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseStaticFiles();
var supportedCultures = new[] { "en-US", "vi-VN" };
var localizationOptions = new RequestLocalizationOptions()
    .SetDefaultCulture("en-US")
    .AddSupportedCultures(supportedCultures)
    .AddSupportedUICultures(supportedCultures);
app.UseRequestLocalization(localizationOptions);
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();

public partial class Program
{
}