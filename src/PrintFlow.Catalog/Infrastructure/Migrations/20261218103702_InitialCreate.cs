using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PrintFlow.Catalog.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "formats",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_formats", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "materials",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_materials", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "pricing_settings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    UrgencyRate = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    DeliveryFee = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    VolumeThreshold = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    VolumeDiscountRate = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pricing_settings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "products",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    MinQuantity = table.Column<int>(type: "integer", nullable: false),
                    SetupFee = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_products", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "promo_codes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DiscountRate = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    MinSubtotal = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    ValidFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ValidTo = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_promo_codes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "service_options",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    ChargeType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Price = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_service_options", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "product_variants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    MaterialId = table.Column<Guid>(type: "uuid", nullable: false),
                    FormatId = table.Column<Guid>(type: "uuid", nullable: false),
                    PrintMode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    SupportsUrgent = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_variants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_product_variants_formats_FormatId",
                        column: x => x.FormatId,
                        principalTable: "formats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_variants_materials_MaterialId",
                        column: x => x.MaterialId,
                        principalTable: "materials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_variants_products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "product_services",
                columns: table => new
                {
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceOptionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_services", x => new { x.ProductId, x.ServiceOptionId });
                    table.ForeignKey(
                        name: "FK_product_services_products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_product_services_service_options_ServiceOptionId",
                        column: x => x.ServiceOptionId,
                        principalTable: "service_options",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "formats",
                columns: new[] { "Id", "Code", "Name" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0003-000000000001"), "Card90X50", "90x50 mm" },
                    { new Guid("00000000-0000-0000-0003-000000000002"), "A5", "A5" },
                    { new Guid("00000000-0000-0000-0003-000000000003"), "A4", "A4" },
                    { new Guid("00000000-0000-0000-0003-000000000004"), "A3", "A3" },
                    { new Guid("00000000-0000-0000-0003-000000000005"), "A2", "A2" },
                    { new Guid("00000000-0000-0000-0003-000000000006"), "A1", "A1" }
                });

            migrationBuilder.InsertData(
                table: "materials",
                columns: new[] { "Id", "Code", "IsActive", "Name" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0002-000000000001"), "Standard", true, "Standard" },
                    { new Guid("00000000-0000-0000-0002-000000000002"), "Glossy", true, "Glossy" },
                    { new Guid("00000000-0000-0000-0002-000000000003"), "Textured", true, "Textured" }
                });

            migrationBuilder.InsertData(
                table: "pricing_settings",
                columns: new[] { "Id", "Currency", "DeliveryFee", "UpdatedAt", "UrgencyRate", "Version", "VolumeDiscountRate", "VolumeThreshold" },
                values: new object[] { new Guid("00000000-0000-0000-0005-000000000001"), "EUR", 10.00m, new DateTimeOffset(new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 0.20m, 1, 0.05m, 100.00m });

            migrationBuilder.InsertData(
                table: "products",
                columns: new[] { "Id", "Code", "IsActive", "MinQuantity", "Name", "SetupFee" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0001-000000000001"), "BusinessCard", true, 100, "Business Card", 5.00m },
                    { new Guid("00000000-0000-0000-0001-000000000002"), "Poster", true, 1, "Poster", 8.00m },
                    { new Guid("00000000-0000-0000-0001-000000000003"), "Booklet", true, 50, "Booklet", 10.00m }
                });

            migrationBuilder.InsertData(
                table: "promo_codes",
                columns: new[] { "Id", "Code", "DiscountRate", "IsActive", "MinSubtotal", "ValidFrom", "ValidTo" },
                values: new object[] { new Guid("00000000-0000-0000-0006-000000000001"), "PRINT10", 0.10m, true, 50.00m, new DateTimeOffset(new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2030, 12, 31, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "service_options",
                columns: new[] { "Id", "ChargeType", "Code", "IsActive", "Name", "Price" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0004-000000000001"), "PerUnit", "Lamination", true, "Lamination", 0.15m },
                    { new Guid("00000000-0000-0000-0004-000000000002"), "PerUnit", "RoundedCorners", true, "Rounded corners", 0.05m },
                    { new Guid("00000000-0000-0000-0004-000000000003"), "Fixed", "Packaging", true, "Packaging", 2.00m }
                });

            migrationBuilder.InsertData(
                table: "product_services",
                columns: new[] { "ProductId", "ServiceOptionId" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0001-000000000001"), new Guid("00000000-0000-0000-0004-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000001"), new Guid("00000000-0000-0000-0004-000000000002") },
                    { new Guid("00000000-0000-0000-0001-000000000001"), new Guid("00000000-0000-0000-0004-000000000003") },
                    { new Guid("00000000-0000-0000-0001-000000000002"), new Guid("00000000-0000-0000-0004-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000002"), new Guid("00000000-0000-0000-0004-000000000003") },
                    { new Guid("00000000-0000-0000-0001-000000000003"), new Guid("00000000-0000-0000-0004-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000003"), new Guid("00000000-0000-0000-0004-000000000003") }
                });

            migrationBuilder.InsertData(
                table: "product_variants",
                columns: new[] { "Id", "FormatId", "IsActive", "MaterialId", "PrintMode", "ProductId", "SupportsUrgent", "UnitPrice" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0007-000000000001"), new Guid("00000000-0000-0000-0003-000000000001"), true, new Guid("00000000-0000-0000-0002-000000000001"), "SingleSided", new Guid("00000000-0000-0000-0001-000000000001"), true, 0.05m },
                    { new Guid("00000000-0000-0000-0007-000000000002"), new Guid("00000000-0000-0000-0003-000000000001"), true, new Guid("00000000-0000-0000-0002-000000000001"), "DoubleSided", new Guid("00000000-0000-0000-0001-000000000001"), true, 0.08m },
                    { new Guid("00000000-0000-0000-0007-000000000003"), new Guid("00000000-0000-0000-0003-000000000001"), true, new Guid("00000000-0000-0000-0002-000000000002"), "SingleSided", new Guid("00000000-0000-0000-0001-000000000001"), true, 0.07m },
                    { new Guid("00000000-0000-0000-0007-000000000004"), new Guid("00000000-0000-0000-0003-000000000001"), true, new Guid("00000000-0000-0000-0002-000000000002"), "DoubleSided", new Guid("00000000-0000-0000-0001-000000000001"), true, 0.10m },
                    { new Guid("00000000-0000-0000-0007-000000000005"), new Guid("00000000-0000-0000-0003-000000000001"), true, new Guid("00000000-0000-0000-0002-000000000003"), "SingleSided", new Guid("00000000-0000-0000-0001-000000000001"), false, 0.09m },
                    { new Guid("00000000-0000-0000-0007-000000000006"), new Guid("00000000-0000-0000-0003-000000000001"), true, new Guid("00000000-0000-0000-0002-000000000003"), "DoubleSided", new Guid("00000000-0000-0000-0001-000000000001"), false, 0.13m },
                    { new Guid("00000000-0000-0000-0007-000000000007"), new Guid("00000000-0000-0000-0003-000000000004"), true, new Guid("00000000-0000-0000-0002-000000000001"), "SingleSided", new Guid("00000000-0000-0000-0001-000000000002"), true, 1.20m },
                    { new Guid("00000000-0000-0000-0007-000000000008"), new Guid("00000000-0000-0000-0003-000000000004"), true, new Guid("00000000-0000-0000-0002-000000000002"), "SingleSided", new Guid("00000000-0000-0000-0001-000000000002"), true, 1.50m },
                    { new Guid("00000000-0000-0000-0007-000000000009"), new Guid("00000000-0000-0000-0003-000000000005"), true, new Guid("00000000-0000-0000-0002-000000000001"), "SingleSided", new Guid("00000000-0000-0000-0001-000000000002"), true, 2.00m },
                    { new Guid("00000000-0000-0000-0007-000000000010"), new Guid("00000000-0000-0000-0003-000000000005"), true, new Guid("00000000-0000-0000-0002-000000000002"), "SingleSided", new Guid("00000000-0000-0000-0001-000000000002"), true, 2.50m },
                    { new Guid("00000000-0000-0000-0007-000000000011"), new Guid("00000000-0000-0000-0003-000000000006"), true, new Guid("00000000-0000-0000-0002-000000000001"), "SingleSided", new Guid("00000000-0000-0000-0001-000000000002"), true, 3.50m },
                    { new Guid("00000000-0000-0000-0007-000000000012"), new Guid("00000000-0000-0000-0003-000000000006"), true, new Guid("00000000-0000-0000-0002-000000000002"), "SingleSided", new Guid("00000000-0000-0000-0001-000000000002"), true, 4.20m },
                    { new Guid("00000000-0000-0000-0007-000000000013"), new Guid("00000000-0000-0000-0003-000000000003"), true, new Guid("00000000-0000-0000-0002-000000000001"), "DoubleSided", new Guid("00000000-0000-0000-0001-000000000003"), true, 0.60m },
                    { new Guid("00000000-0000-0000-0007-000000000014"), new Guid("00000000-0000-0000-0003-000000000003"), true, new Guid("00000000-0000-0000-0002-000000000002"), "DoubleSided", new Guid("00000000-0000-0000-0001-000000000003"), true, 0.75m },
                    { new Guid("00000000-0000-0000-0007-000000000015"), new Guid("00000000-0000-0000-0003-000000000002"), true, new Guid("00000000-0000-0000-0002-000000000001"), "DoubleSided", new Guid("00000000-0000-0000-0001-000000000003"), true, 0.40m },
                    { new Guid("00000000-0000-0000-0007-000000000016"), new Guid("00000000-0000-0000-0003-000000000002"), true, new Guid("00000000-0000-0000-0002-000000000002"), "DoubleSided", new Guid("00000000-0000-0000-0001-000000000003"), true, 0.50m }
                });

            migrationBuilder.CreateIndex(
                name: "IX_formats_Code",
                table: "formats",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_materials_Code",
                table: "materials",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_pricing_settings_Version",
                table: "pricing_settings",
                column: "Version",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_services_ServiceOptionId",
                table: "product_services",
                column: "ServiceOptionId");

            migrationBuilder.CreateIndex(
                name: "IX_product_variants_FormatId",
                table: "product_variants",
                column: "FormatId");

            migrationBuilder.CreateIndex(
                name: "IX_product_variants_MaterialId",
                table: "product_variants",
                column: "MaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_product_variants_ProductId_MaterialId_FormatId_PrintMode",
                table: "product_variants",
                columns: new[] { "ProductId", "MaterialId", "FormatId", "PrintMode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_products_Code",
                table: "products",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_promo_codes_Code",
                table: "promo_codes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_service_options_Code",
                table: "service_options",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pricing_settings");

            migrationBuilder.DropTable(
                name: "product_services");

            migrationBuilder.DropTable(
                name: "product_variants");

            migrationBuilder.DropTable(
                name: "promo_codes");

            migrationBuilder.DropTable(
                name: "service_options");

            migrationBuilder.DropTable(
                name: "formats");

            migrationBuilder.DropTable(
                name: "materials");

            migrationBuilder.DropTable(
                name: "products");
        }
    }
}
