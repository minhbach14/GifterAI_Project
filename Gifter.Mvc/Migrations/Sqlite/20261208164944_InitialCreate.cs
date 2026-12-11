using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Gifter.Mvc.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GiftReplies",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", unicode: false, maxLength: 80, nullable: false),
                    OwnerId = table.Column<string>(type: "TEXT", unicode: false, maxLength: 32, nullable: false),
                    ConversationId = table.Column<string>(type: "TEXT", unicode: false, maxLength: 80, nullable: false),
                    RequestId = table.Column<string>(type: "TEXT", unicode: false, maxLength: 80, nullable: false),
                    Prompt = table.Column<string>(type: "TEXT", maxLength: 1500, nullable: false),
                    Answer = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    Mode = table.Column<string>(type: "TEXT", unicode: false, maxLength: 16, nullable: false),
                    DetailsJson = table.Column<string>(type: "TEXT", nullable: false),
                    Rating = table.Column<string>(type: "TEXT", unicode: false, maxLength: 10, nullable: true),
                    RatedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GiftReplies", x => x.Id);
                    table.CheckConstraint("CK_GiftReplies_Rating", "[Rating] IS NULL OR [Rating] IN ('useful', 'unhelpful')");
                });

            migrationBuilder.CreateTable(
                name: "Products",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", unicode: false, maxLength: 80, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Price = table.Column<int>(type: "INTEGER", nullable: false),
                    Currency = table.Column<string>(type: "TEXT", unicode: false, maxLength: 3, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Keywords = table.Column<string>(type: "TEXT", nullable: false),
                    Interests = table.Column<string>(type: "TEXT", nullable: false),
                    Purposes = table.Column<string>(type: "TEXT", nullable: false),
                    Occasions = table.Column<string>(type: "TEXT", nullable: false),
                    Recipients = table.Column<string>(type: "TEXT", nullable: false),
                    MatchTerms = table.Column<string>(type: "TEXT", nullable: false),
                    ImageIndex = table.Column<int>(type: "INTEGER", nullable: true),
                    Merchant = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    PurchaseUrl = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: false),
                    LinkType = table.Column<string>(type: "TEXT", unicode: false, maxLength: 16, nullable: false),
                    CategoryId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                    table.CheckConstraint("CK_Products_Price", "[Price] >= 0");
                    table.ForeignKey(
                        name: "FK_Products_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Categories",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Một góc thư giãn" },
                    { 2, "Trà & những câu chuyện" },
                    { 3, "Chạm vào thiên nhiên" },
                    { 4, "Giữ lại cảm hứng" },
                    { 5, "Bạn đồng hành mỗi ngày" },
                    { 6, "Nhà là nơi để nghỉ" },
                    { 7, "Cho người yêu âm nhạc" },
                    { 8, "Những điều giản dị" },
                    { 9, "Một chút lãng mạn" }
                });

            migrationBuilder.InsertData(
                table: "Products",
                columns: new[] { "Id", "CategoryId", "Currency", "Description", "ImageIndex", "Interests", "Keywords", "LinkType", "MatchTerms", "Merchant", "Name", "Occasions", "Price", "PurchaseUrl", "Purposes", "Recipients" },
                values: new object[,]
                {
                    { "bottle", 5, "VND", "Mang một chút ấm áp theo mỗi chuyến đi hay ngày làm việc.", 4, "[\"travel\"]", "[\"Di chuy\\u1EC3n\",\"Thi\\u1EBFt th\\u1EF1c\",\"T\\u1ED1i gi\\u1EA3n\"]", "search", "[\"b\\u00ECnh gi\\u1EEF nhi\\u1EC7t\",\"b\\u00ECnh n\\u01B0\\u1EDBc\"]", "Shopee", "Bình giữ nhiệt ngày thong dong", "[\"graduation\",\"birthday\",\"thanks\"]", 329000, "https://shopee.vn/search?keyword=b%C3%ACnh%20gi%E1%BB%AF%20nhi%E1%BB%87t%20xanh%20sage%20500ml", "[\"practical\"]", "[\"dad\",\"friend\",\"colleague\"]" },
                    { "candle-lamp", 1, "VND", "Một góc sáng dịu dàng cho những buổi tối nghỉ ngơi.", 0, "[\"relaxation\",\"home\"]", "[\"Th\\u01B0 gi\\u00E3n\",\"\\u1EA4m \\u00E1p\",\"Trang tr\\u00ED\"]", "search", "[\"\\u0111\\u00E8n h\\u00E2m n\\u1EBFn\",\"n\\u1EBFn th\\u01A1m\"]", "Shopee", "Đèn hâm nến ánh chiều", "[\"birthday\",\"anniversary\"]", 459000, "https://shopee.vn/search?keyword=%C4%91%C3%A8n%20h%C3%A2m%20n%E1%BA%BFn%20c%C3%B3%20h%E1%BA%B9n%20gi%E1%BB%9D", "[\"relaxing\",\"sentimental\"]", "[\"mom\",\"partner\"]" },
                    { "garden-kit", 3, "VND", "Thêm một niềm vui nhỏ vào thói quen chăm cây mỗi ngày.", 2, "[\"gardening\",\"home\"]", "[\"L\\u00E0m v\\u01B0\\u1EDDn\",\"Thi\\u00EAn nhi\\u00EAn\",\"Thi\\u1EBFt th\\u1EF1c\"]", "search", "[\"l\\u00E0m v\\u01B0\\u1EDDn\",\"tr\\u1ED3ng c\\u00E2y\",\"c\\u00E2y c\\u1EA3nh\"]", "Shopee", "Một khu vườn nho nhỏ", "[\"birthday\",\"just-because\"]", 279000, "https://shopee.vn/search?keyword=b%E1%BB%99%20d%E1%BB%A5ng%20c%E1%BB%A5%20l%C3%A0m%20v%C6%B0%E1%BB%9Dn%20mini%20ch%E1%BA%ADu%20c%C3%A2y", "[\"practical\",\"relaxing\"]", "[\"mom\",\"dad\"]" },
                    { "headphones", 7, "VND", "Để họ mang theo những giai điệu yêu thích mỗi ngày.", 6, "[\"music\",\"travel\"]", "[\"\\u00C2m nh\\u1EA1c\",\"Ri\\u00EAng t\\u01B0\",\"Di chuy\\u1EC3n\"]", "search", "[\"nghe nh\\u1EA1c\",\"tai nghe\"]", "Shopee", "Tai nghe khoảng trời riêng", "[\"birthday\",\"graduation\"]", 1290000, "https://shopee.vn/search?keyword=tai%20nghe%20kh%C3%B4ng%20d%C3%A2y%20ch%E1%BB%A5p%20tai%20m%C3%A0u%20kem", "[\"practical\",\"relaxing\"]", "[\"partner\",\"friend\",\"sibling\"]" },
                    { "journal", 4, "VND", "Một nơi để cất những ý tưởng, dự định và lời nhắn riêng.", 3, "[\"reading\",\"creative\"]", "[\"Vi\\u1EBFt l\\u00E1ch\",\"S\\u00E1ng t\\u1EA1o\",\"T\\u1ED1i gi\\u1EA3n\"]", "search", "[\"vi\\u1EBFt nh\\u1EADt k\\u00FD\",\"vi\\u1EBFt l\\u00E1ch\",\"s\\u1ED5 tay\"]", "Shopee", "Sổ vải những điều nho nhỏ", "[\"graduation\",\"birthday\",\"thanks\"]", 189000, "https://shopee.vn/search?keyword=s%E1%BB%95%20tay%20b%C3%ACa%20v%E1%BA%A3i%20k%C3%A8m%20b%C3%BAt", "[\"practical\",\"sentimental\"]", "[\"friend\",\"partner\",\"colleague\",\"sibling\"]" },
                    { "music-box", 9, "VND", "Một giai điệu nhỏ để gợi nhớ một kỷ niệm của riêng hai người.", 8, "[\"music\",\"home\",\"creative\"]", "[\"K\\u1EF7 ni\\u1EC7m\",\"\\u00C2m nh\\u1EA1c\",\"T\\u00ECnh c\\u1EA3m\"]", "search", "[\"h\\u1ED9p nh\\u1EA1c\"]", "Shopee", "Hộp nhạc một lời chưa nói", "[\"anniversary\",\"birthday\"]", 429000, "https://shopee.vn/search?keyword=h%E1%BB%99p%20nh%E1%BA%A1c%20g%E1%BB%97%20ng%E1%BB%B1a%20xoay", "[\"sentimental\",\"relaxing\"]", "[\"partner\",\"friend\",\"sibling\"]" },
                    { "tea-set", 2, "VND", "Dành cho những cuộc trò chuyện bên tách trà ấm.", 1, "[\"cooking\",\"home\",\"relaxation\"]", "[\"Tr\\u00E0 chi\\u1EC1u\",\"G\\u1ED1m m\\u1ED9c\",\"Th\\u1EE7 c\\u00F4ng\"]", "search", "[\"u\\u1ED1ng tr\\u00E0\",\"b\\u1ED9 \\u1EA5m tr\\u00E0\",\"pha tr\\u00E0\"]", "Shopee", "Bộ trà gốm một chiều an", "[\"birthday\",\"thanks\",\"holiday\"]", 389000, "https://shopee.vn/search?keyword=b%E1%BB%99%20%E1%BA%A5m%20tr%C3%A0%20g%E1%BB%91m%20s%E1%BB%A9%202%20ch%C3%A9n", "[\"practical\",\"sentimental\",\"relaxing\"]", "[\"mom\",\"dad\"]" },
                    { "throw", 6, "VND", "Một cái ôm mềm mại cho những buổi đọc sách trên sofa.", 5, "[\"relaxation\",\"home\",\"reading\"]", "[\"\\u1EA4m \\u00E1p\",\"Th\\u01B0 gi\\u00E3n\",\"M\\u1EC1m m\\u1EA1i\"]", "search", "[\"ch\\u0103n len\",\"ch\\u0103n m\\u1ECFng\"]", "Shopee", "Chăn len ôm một ngày dài", "[\"birthday\",\"holiday\"]", 549000, "https://shopee.vn/search?keyword=ch%C4%83n%20len%20d%E1%BB%87t%20kim%20m%C3%A0u%20kem%20sofa", "[\"practical\",\"relaxing\",\"sentimental\"]", "[\"mom\",\"dad\",\"partner\"]" },
                    { "tote", 8, "VND", "Đựng một cuốn sách, vài món đồ và cả một ngày nhiều cảm hứng.", 7, "[\"creative\",\"travel\",\"reading\"]", "[\"T\\u00FAi v\\u1EA3i\",\"S\\u00E1ng t\\u1EA1o\",\"H\\u1EB1ng ng\\u00E0y\"]", "search", "[\"t\\u00FAi v\\u1EA3i\",\"t\\u00FAi tote\"]", "Shopee", "Túi vải mang điều dễ thương", "[\"graduation\",\"just-because\",\"thanks\"]", 159000, "https://shopee.vn/search?keyword=t%C3%BAi%20tote%20canvas%20th%C3%AAu%20l%C3%A1", "[\"practical\",\"sentimental\"]", "[\"friend\",\"partner\",\"colleague\",\"sibling\"]" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_Name",
                table: "Categories",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GiftReplies_OwnerId_ConversationId_RequestId",
                table: "GiftReplies",
                columns: new[] { "OwnerId", "ConversationId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GiftReplies_RatedAt",
                table: "GiftReplies",
                column: "RatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Products_CategoryId",
                table: "Products",
                column: "CategoryId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GiftReplies");

            migrationBuilder.DropTable(
                name: "Products");

            migrationBuilder.DropTable(
                name: "Categories");
        }
    }
}
