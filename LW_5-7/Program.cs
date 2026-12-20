using Hotel.DAL.Data;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;


namespace LW_5_7;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddControllers();
        builder.Services.AddOpenApi();
        builder.Services.AddProblemDetails();
        builder.Services.AddDbContext<AppDbContext>(options => 
            options.UseSqlite(builder.Configuration.GetConnectionString("SQLLLLLLL_DBBBB"))
        );

        var app = builder.Build();
        
        app.UseExceptionHandler();
        
        if(app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
            app.MapGet("/", () => Results.Redirect("/scalar"));
        }

        app.UseHttpsRedirection();
        app.MapControllers();
        app.Run();
    }
}
