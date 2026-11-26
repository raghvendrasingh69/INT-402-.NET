using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using STM.Models;

namespace STM.Data;

public class AppDbContext : IdentityDbContext<IdentityUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<Destination> Destinations => Set<Destination>();
    public DbSet<Interest> Interests => Set<Interest>();
    public DbSet<DestinationInterest> DestinationInterests => Set<DestinationInterest>();
    public DbSet<Hotel> Hotels => Set<Hotel>();
    public DbSet<TransportOption> TransportOptions => Set<TransportOption>();
    public DbSet<Attraction> Attractions => Set<Attraction>();
    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<ItineraryItem> ItineraryItems => Set<ItineraryItem>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<UserBookingRow> UserBookings => Set<UserBookingRow>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<UserBookingRow>(e =>
        {
            e.HasNoKey();
            e.ToView("vw_UserBookings");
        });

        b.Entity<AppUser>(e =>
        {
            e.ToTable("Users");
            e.HasKey(x => x.UserId);
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.IdentityUserId).IsUnique();
        });

        b.Entity<Destination>().ToTable("Destinations");
        b.Entity<Interest>().ToTable("Interests");
        b.Entity<Hotel>().ToTable("Hotels");
        b.Entity<Attraction>().ToTable("Attractions");
        b.Entity<Trip>().ToTable("Trips");
        b.Entity<Booking>().ToTable("Bookings");
        b.Entity<Expense>().ToTable("Expenses");

        b.Entity<TransportOption>(e =>
        {
            e.ToTable("TransportOptions");
            e.HasKey(x => x.TransportId);
        });

        b.Entity<ItineraryItem>(e =>
        {
            e.ToTable("ItineraryItems");
            e.HasKey(x => x.ItemId);
        });

        b.Entity<DestinationInterest>(e =>
        {
            e.ToTable("DestinationInterests");
            e.HasKey(x => new { x.DestinationId, x.InterestId });
            e.HasOne(x => x.Destination).WithMany(d => d.DestinationInterests)
             .HasForeignKey(x => x.DestinationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Interest).WithMany(i => i.DestinationInterests)
             .HasForeignKey(x => x.InterestId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Booking>()
         .HasOne(x => x.Trip).WithOne(t => t.Booking)
         .HasForeignKey<Booking>(x => x.TripId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Booking>().HasIndex(x => x.TripId).IsUnique();

        b.Entity<ItineraryItem>().HasOne(x => x.Trip).WithMany(t => t.ItineraryItems)
         .HasForeignKey(x => x.TripId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ItineraryItem>().HasOne(x => x.Attraction).WithMany()
         .HasForeignKey(x => x.AttractionId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Expense>().HasOne(x => x.Trip).WithMany(t => t.Expenses)
         .HasForeignKey(x => x.TripId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<Trip>(e =>
        {
            e.HasOne(x => x.User).WithMany(u => u.Trips).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Destination).WithMany().HasForeignKey(x => x.DestinationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Hotel).WithMany().HasForeignKey(x => x.HotelId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Transport).WithMany().HasForeignKey(x => x.TransportId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.Status });
        });

        b.Entity<ItineraryItem>().HasIndex(x => new { x.TripId, x.DayNumber, x.SortOrder });
    }
}