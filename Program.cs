
using StudyFlow.DAL;

using Microsoft.EntityFrameworkCore;
using StudyFlow.Models;

using Microsoft.AspNetCore.Identity;


var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

//Adds Session support 

builder.Services.AddDistributedMemoryCache();


//Making sure users are  logged in to monitor unauthorized activity
/* builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<StudyFlowDbContext>(); */

builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<StudyFlowDbContext>();

/* builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/User/Login";
    options.LogoutPath = "/User/Logout";
    options.AccessDeniedPath = "/User/Login";
}); */

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/User/Login";
    options.LogoutPath = "/User/Logout";

    // Redirect authenticated users without permission
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
});


//Keeps users logged in based on client-side data

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});



//DB Context
builder.Services.AddDbContext<StudyFlowDbContext>(options =>
{
    options.UseSqlite(builder.Configuration["ConnectionStrings:StudyFlowDbContextConnection"]);
});

builder.Services.AddScoped<IBookingRepository, BookingRepository>();
builder.Services.AddScoped<IStudySessionRepository, StudySessionRepository>();


var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
    DbInit.Seed(app);
}

//
app.UseSession();
app.MapStaticAssets();


//Authorisation and Authentication
app.UseAuthentication();
app.UseAuthorization();


app.MapDefaultControllerRoute();
app.MapRazorPages();
app.Run();
