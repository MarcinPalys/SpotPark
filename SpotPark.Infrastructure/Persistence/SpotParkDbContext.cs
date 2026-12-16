using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Enums;
using SpotPark.Infrastructure.Identity;

namespace SpotPark.Infrastructure.Persistence;

public class SpotParkDbContext : IdentityDbContext<ApplicationUser>
{
    public SpotParkDbContext(DbContextOptions<SpotParkDbContext> options) : base(options) { }

    public DbSet<ParkingSpot> ParkingSpots { get; set; }
    public DbSet<ParkingSpotImage> ParkingSpotImages { get; set; }
    public DbSet<Reservation> Reservations { get; set; }
    public DbSet<Payment> Payments { get; set; }
    public DbSet<Review> Reviews { get; set; }
    public DbSet<ParkingSpotAvailability> ParkingSpotAvailabilities { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Needed by the EXCLUDE constraints (GiST index over "ParkingSpotId" = and time range &&).
        modelBuilder.HasPostgresExtension("btree_gist");

        modelBuilder.Entity<ParkingSpot>(e =>
        {
            e.Property(p => p.PricePerHour).HasColumnType("decimal(10,2)");
            e.Property(p => p.Title).HasMaxLength(ParkingSpot.TitleMaxLength);
            e.Property(p => p.Address).HasMaxLength(ParkingSpot.AddressMaxLength);
            e.Property(p => p.Description).HasMaxLength(ParkingSpot.DescriptionMaxLength);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ParkingSpot_Price",
                    $"\"PricePerHour\" > 0 AND \"PricePerHour\" <= {ParkingSpot.MaxPricePerHour}");
                t.HasCheckConstraint("CK_ParkingSpot_Coordinates",
                    "\"Latitude\" BETWEEN -90 AND 90 AND \"Longitude\" BETWEEN -180 AND 180");
            });
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.OwnerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Reservation>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_Reservation_Range", "\"EndDate\" > \"StartDate\""));
            e.Property(r => r.TotalCost).HasColumnType("decimal(10,2)");
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.DriverId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Payment>(e =>
        {
            e.Property(p => p.Amount).HasColumnType("decimal(10,2)");
            e.Property(p => p.Currency).HasMaxLength(3);
            e.Property(p => p.SessionId).HasMaxLength(100);
            e.HasIndex(p => p.SessionId).IsUnique();
        });

        modelBuilder.Entity<Review>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_Review_Rating", "\"Rating\" BETWEEN 1 AND 5"));
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.AuthorId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ParkingSpotAvailability>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint(
                "CK_ParkingSpotAvailability_Range", "\"EndDate\" > \"StartDate\""));
            e.HasOne(a => a.ParkingSpot)
                .WithMany(p => p.Availabilities)
                .HasForeignKey(a => a.ParkingSpotId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(a => new { a.ParkingSpotId, a.StartDate });
        });
    }
}
