using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using BillingService.Data;

#nullable disable

namespace BillingService.Migrations
{
    [DbContext(typeof(BillingDbContext))]
    partial class BillingDbContextModelSnapshot : ModelSnapshot
    {
        protected override void BuildModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            modelBuilder
                .HasAnnotation("ProductVersion", "8.0.11")
                .HasAnnotation("Relational:MaxIdentifierLength", 63);

            NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

            modelBuilder.Entity("BillingService.Domain.Bill", b =>
                {
                    b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uuid");
                    b.Property<decimal>("Amount").HasPrecision(18, 2).HasColumnType("numeric(18,2)");
                    b.Property<DateTime>("CreatedAt").HasColumnType("timestamp with time zone");
                    b.Property<string>("CustomerName").IsRequired().HasMaxLength(150).HasColumnType("character varying(150)");
                    b.Property<string>("InvoiceNumber").IsRequired().HasMaxLength(50).HasColumnType("character varying(50)");
                    b.Property<Guid>("OrderId").HasColumnType("uuid");
                    b.Property<string>("Status").IsRequired().HasMaxLength(50).HasColumnType("character varying(50)");
                    b.Property<Guid>("UserId").HasColumnType("uuid");
                    b.HasKey("Id");
                    b.HasIndex("InvoiceNumber").IsUnique();
                    b.ToTable("bills", (string)null);
                });
#pragma warning restore 612, 618
        }
    }
}
