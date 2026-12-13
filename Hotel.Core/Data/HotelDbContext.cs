using Hotel.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Core.Data;

public class HotelDbContext(DbContextOptions<HotelDbContext> options) : DbContext(options)
{
    public DbSet<Utilisateur> Utilisateurs => Set<Utilisateur>();
    public DbSet<Hotel.Core.Models.Client> Clients { get; set; }
    public DbSet<Employe> Employes => Set<Employe>();
    
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    
    public DbSet<TypeChambre> TypesChambre => Set<TypeChambre>();
    public DbSet<Chambre> Chambres => Set<Chambre>();
    public DbSet<Tarif> Tarifs => Set<Tarif>();
    public DbSet<ImageChambre> Images => Set<ImageChambre>();
    public DbSet<Indisponibilite> Indisponibilites => Set<Indisponibilite>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<LigneReservation> LignesReservation => Set<LigneReservation>();
    public DbSet<Paiement> Paiements => Set<Paiement>();
    public DbSet<Alerte> Alertes => Set<Alerte>();
    public DbSet<EmailNotification> Emails => Set<EmailNotification>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<decimal>().HavePrecision(10, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Inheritance: one table with a discriminator column (JPA SINGLE_TABLE)
        b.Entity<Utilisateur>().Property(u => u.Email).HasMaxLength(150);
        b.Entity<Chambre>().Property(c => c.Numero).HasMaxLength(20);
        b.Entity<Reservation>().Property(r => r.Reference).HasMaxLength(50);

        


        b.Entity<UserSession>(entity =>
        {
            entity.ToTable("UserSessions");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.UserType).HasMaxLength(20).IsRequired();
            entity.Property(s => s.TokenHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(s => s.TokenHash).IsUnique();
            entity.HasIndex(s => new { s.UserId, s.UserType });
            entity.HasIndex(s => s.ExpiresAtUtc);
        });
        
        b.Entity<Reservation>()
            .HasOne(r => r.Client).WithMany(c => c.Reservations)
            .HasForeignKey(r => r.ClientId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<Reservation>()
            .HasOne(r => r.Employe).WithMany(e => e.ReservationsTraitees)
            .HasForeignKey(r => r.EmployeId).OnDelete(DeleteBehavior.ClientSetNull);

        b.Entity<Chambre>()
            .HasOne(c => c.TypeChambre).WithMany(t => t.Chambres)
            .HasForeignKey(c => c.TypeChambreId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<LigneReservation>()
            .HasOne(l => l.Chambre).WithMany(c => c.LignesReservation)
            .HasForeignKey(l => l.ChambreId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<Alerte>()
            .HasOne(a => a.Reservation).WithMany(r => r.Alertes)
            .HasForeignKey(a => a.ReservationId).OnDelete(DeleteBehavior.SetNull);

        b.Entity<EmailNotification>()
            .HasOne(m => m.Reservation).WithMany(r => r.Emails)
            .HasForeignKey(m => m.ReservationId).OnDelete(DeleteBehavior.SetNull);
    }
}