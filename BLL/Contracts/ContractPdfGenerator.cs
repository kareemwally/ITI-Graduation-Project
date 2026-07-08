using BLL.DTOs.Contracts;
using DAL.Models;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Reflection;
using System.Text.Json;
using Document = QuestPDF.Fluent.Document;

namespace BLL.Contracts
{
    /// <summary>
    /// Renders the supply-agreement contract as a real PDF (QuestPDF, Community license).
    /// The Amiri font ships as an embedded resource so Arabic renders identically on any host —
    /// no dependency on fonts installed on the server.
    /// </summary>
    public static class ContractPdfGenerator
    {
        private const string FontFamily = "Amiri";

        static ContractPdfGenerator()
        {
            QuestPDF.Settings.License = LicenseType.Community;

            var assembly = Assembly.GetExecutingAssembly();
            foreach (var resource in new[]
                     {
                         "BLL.Assets.Fonts.Amiri-Regular.ttf",
                         "BLL.Assets.Fonts.Amiri-Bold.ttf"
                     })
            {
                using var stream = assembly.GetManifestResourceStream(resource)
                    ?? throw new InvalidOperationException($"Embedded font '{resource}' not found.");
                FontManager.RegisterFontWithCustomName(FontFamily, stream);
            }
        }

        public static byte[] Generate(Order order, bool signedByBuyer, bool signedBySeller)
        {
            var buyerFactory = order.Buyer.Factory;
            var sellerFactory = order.Seller.Factory;
            var contractNumber = $"FYD-{order.Id + 2000}";
            var generatedAt = DateTime.UtcNow;

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(36);
                    page.ContentFromRightToLeft();
                    page.DefaultTextStyle(t => t.FontFamily(FontFamily).FontSize(11));

                    page.Header().Column(header =>
                    {
                        header.Item().AlignCenter().Text("عقد اتفاقية توريد - منصة فايد")
                            .FontSize(18).Bold();
                        header.Item().PaddingTop(4).AlignCenter()
                            .Text($"رقم العقد: {contractNumber}    |    تاريخ الإنشاء: {generatedAt:yyyy-MM-dd HH:mm} UTC")
                            .FontSize(10).FontColor(Colors.Grey.Darken2);
                        header.Item().PaddingTop(8).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
                    });

                    page.Content().PaddingVertical(10).Column(col =>
                    {
                        col.Spacing(12);

                        col.Item().Element(c => PartySection(c, "الطرف الأول (المشتري)",
                            order.Buyer, buyerFactory));
                        col.Item().Element(c => PartySection(c, "الطرف الثاني (المورد)",
                            order.Seller, sellerFactory));

                        col.Item().Element(c => SectionTitle(c, "بنود الاتفاق"));
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(3);
                            });
                            Row(table, "الكمية المتفق عليها", $"{order.AgreedQuantity}");
                            Row(table, "سعر الوحدة", $"{order.AgreedPricePerUnit:N2} ج.م");
                            Row(table, "الإجمالي", $"{order.AgreedQuantity * order.AgreedPricePerUnit:N2} ج.م");
                            Row(table, "تاريخ التسليم", order.DeliveryDate is null ? "-" : $"{order.DeliveryDate:yyyy-MM-dd}");
                            Row(table, "عنوان التسليم", order.DeliveryAddress ?? "-");
                        });

                        col.Item().Element(c => SectionTitle(c, "البنود المالية"));
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(3);
                            });
                            Row(table, "نسبة العربون", $"{order.DownPaymentPercentage * 100:0.##}%");
                            Row(table, "قيمة العربون", $"{order.DownPaymentAmount:N2} ج.م");
                            Row(table, "عمولة المنصة", $"{order.PlatformCommission:N2} ج.م");
                        });

                        col.Item().Element(c => SectionTitle(c, "بنود الجزاءات"));
                        var clauses = ParsePenaltyClauses(order.ContractTerms);
                        if (clauses.Count == 0)
                        {
                            col.Item().Text("(لا توجد بنود جزاءات مسجلة)")
                                .FontColor(Colors.Grey.Darken1);
                        }
                        else
                        {
                            foreach (var clause in clauses)
                            {
                                col.Item().Row(row =>
                                {
                                    row.AutoItem().PaddingLeft(6).Text("•");
                                    row.RelativeItem().Text(clause.ArabicText);
                                });
                            }
                        }

                        col.Item().PaddingTop(16).Element(c => SectionTitle(c, "التوقيعات"));
                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().Text("توقيع المشتري").Bold();
                                c.Item().PaddingTop(4).Text(signedByBuyer
                                    ? $"{order.Buyer.Name} — {generatedAt:yyyy-MM-dd HH:mm} UTC"
                                    : "________________________");
                            });
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().Text("توقيع المورد").Bold();
                                c.Item().PaddingTop(4).Text(signedBySeller
                                    ? $"{order.Seller.Name} — {generatedAt:yyyy-MM-dd HH:mm} UTC"
                                    : "________________________");
                            });
                        });
                    });

                    page.Footer().AlignCenter().Text("تم الإنشاء بواسطة منصة فايد")
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                });
            });

            return document.GeneratePdf();
        }

        private static void PartySection(IContainer container, string title, User user, Factory? factory)
        {
            container.Column(col =>
            {
                col.Item().Element(c => SectionTitle(c, title));
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(3);
                    });
                    Row(table, "الاسم", user.Name);
                    Row(table, "المصنع", factory?.LegalName ?? "-");
                    Row(table, "كود المصنع", $"FYD-{user.Id + 2000}");
                    Row(table, "الرقم القومي", user.NationalId ?? "-");
                    Row(table, "السجل التجاري", factory?.CommercialRegistryNo ?? "-");
                    Row(table, "البطاقة الضريبية", factory?.TaxCardNo ?? "-");
                });
            });
        }

        private static void SectionTitle(IContainer container, string text)
        {
            container.BorderBottom(1).BorderColor(Colors.Grey.Lighten2)
                .PaddingBottom(2).Text(text).FontSize(13).Bold();
        }

        private static void Row(TableDescriptor table, string label, string value)
        {
            table.Cell().Padding(3).Text(label).Bold().FontColor(Colors.Grey.Darken2);
            table.Cell().Padding(3).Text(value);
        }

        private static List<PenaltyClauseDto> ParsePenaltyClauses(string? contractTermsJson)
        {
            if (string.IsNullOrWhiteSpace(contractTermsJson))
                return new List<PenaltyClauseDto>();

            try
            {
                return JsonSerializer.Deserialize<List<PenaltyClauseDto>>(contractTermsJson)
                       ?? new List<PenaltyClauseDto>();
            }
            catch
            {
                return new List<PenaltyClauseDto>();
            }
        }
    }
}
