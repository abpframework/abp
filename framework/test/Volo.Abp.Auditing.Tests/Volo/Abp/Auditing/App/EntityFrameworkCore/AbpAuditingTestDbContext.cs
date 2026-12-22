using Microsoft.EntityFrameworkCore;
using Volo.Abp.Auditing.App.Entities;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace Volo.Abp.Auditing.App.EntityFrameworkCore;

public class AbpAuditingTestDbContext : AbpDbContext<AbpAuditingTestDbContext>
{
    public DbSet<AppEntityWithAudited> AppEntityWithAudited { get; set; }

    public DbSet<AppEntityWithAuditedAndPropertyHasDisableAuditing> AppEntityWithAuditedAndPropertyHasDisableAuditing { get; set; }

    public DbSet<AppEntityWithOverriddenDisableAuditingProperty> AppEntityWithOverriddenDisableAuditingProperty { get; set; }

    public DbSet<AppEntityWithOverriddenAuditedProperty> AppEntityWithOverriddenAuditedProperty { get; set; }

    public DbSet<AppEntityWithDisableAuditing> AppEntityWithDisableAuditing { get; set; }

    public DbSet<AppEntityWithDisableAuditingAndPropertyHasAudited> AppEntityWithDisableAuditingAndPropertyHasAudited { get; set; }

    public DbSet<AppEntityWithPropertyHasAudited> AppEntityWithPropertyHasAudited { get; set; }

    public DbSet<AppEntityWithSelector> AppEntityWithSelector { get; set; }

    public DbSet<AppFullAuditedEntityWithAudited> AppFullAuditedEntityWithAudited { get; set; }

    public DbSet<AppEntityWithAuditedAndHasCustomAuditingProperties> AppEntityWithAuditedAndHasCustomAuditingProperties { get; set; }

    public DbSet<AppEntityWithSoftDelete> AppEntityWithSoftDelete { get; set; }

    public DbSet<AppEntityWithValueObject> AppEntityWithValueObject { get; set; }

    public DbSet<AppEntityWithNavigations> AppEntityWithNavigations { get; set; }
    public DbSet<AppEntityWithNavigationChildOneToMany> AppEntityWithNavigationChildOneToMany { get; set; }
    public DbSet<AppEntityWithNavigationsAndDisableAuditing> AppEntityWithNavigationsAndDisableAuditing { get; set; }
    public DbSet<AppEntityWithJsonProperty> EntitiesWithObjectProperty { get; set; }
    public DbSet<AppEntityWithComplexProperty> AppEntitiesWithComplexProperty { get; set; }

    public AbpAuditingTestDbContext(DbContextOptions<AbpAuditingTestDbContext> options)
        : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppEntityWithValueObject>(b =>
        {
            b.ConfigureByConvention();
            b.OwnsOne(v => v.AppEntityWithValueObjectAddress);
        });

        modelBuilder.Entity<AppEntityWithNavigations>(b =>
        {
            b.ConfigureByConvention();
            b.OwnsOne(x => x.AppEntityWithValueObjectAddress);
            b.HasOne(x => x.OneToOne).WithOne().HasForeignKey<AppEntityWithNavigationChildOneToOne>(x => x.Id);
            b.HasMany(x => x.OneToMany).WithOne().HasForeignKey(x => x.AppEntityWithNavigationId);
            b.HasMany(x => x.ManyToMany).WithMany(x => x.ManyToMany).UsingEntity<AppEntityWithNavigationsAndAppEntityWithNavigationChildManyToMany>();
        });

        modelBuilder.Entity<AppEntityWithJsonProperty>(b =>
        {
            b.ConfigureByConvention();
            b.OwnsOne(x => x.Data, b2 =>
            {
                b2.ToJson();

                b2.Property<object>("Name")
                    .HasConversion<string>(
                        v => v.ToString(),
                        v => v
                    );

                b2.Property<object>("Value")
                    .HasConversion<string>(
                        v => v.ToString(),
                        v => v
                    );
            });
        });

        modelBuilder.Entity<AppEntityWithComplexProperty>(b =>
        {
            b.ConfigureByConvention();
            b.ComplexProperty(x => x.ContactInformation, cb =>
            {
                cb.Property(x => x.Street).IsRequired();
                cb.ComplexProperty(x => x.Location, lb =>
                {
                    lb.Property(x => x.City).IsRequired();
                });
            });

            b.ComplexProperty(x => x.DisabledContactInformation, cb =>
            {
                cb.Property(x => x.Street).IsRequired();
                cb.ComplexProperty(x => x.Location, lb =>
                {
                    lb.Property(x => x.City).IsRequired();
                });
            });
        });
    }
}
