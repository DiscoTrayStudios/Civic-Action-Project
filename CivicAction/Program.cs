using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using CivicAction.Models;
using CivicAction.Data;
using DotNetEnv;

// Load environment variables from .env
Env.Load();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddHttpContextAccessor();

builder.Services.AddDbContext<CivicActionContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("SmarterASPConnection")
//    options.UseSqlite(builder.Configuration.GetConnectionString("CivicActionContext")
    ?? throw new InvalidOperationException("Connection string 'SmarterASPConnection' not found.")));

builder.Services.AddDefaultIdentity<AppUser>(options => 
    options.SignIn.RequireConfirmedAccount = false)
    .AddEntityFrameworkStores<CivicActionContext>();

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<CivicActionContext>();
    context.Database.Migrate();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.Run();