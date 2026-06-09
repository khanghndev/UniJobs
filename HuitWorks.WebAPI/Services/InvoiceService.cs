using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using HuitWorks.WebAPI.Models;
using HuitWorks.WebAPI.Helpers;

namespace HuitWorks.WebAPI.Services
{
    public class InvoiceService : IInvoiceService
    {
        private readonly ILogger<InvoiceService> _logger;

        public InvoiceService(ILogger<InvoiceService> logger)
        {
            _logger = logger;
        }

        public Task<byte[]> GenerateInvoicePdfAsync(JobTransaction transaction, User user, SubscriptionPackage package)
        {
            QuestPDF.Settings.License = LicenseType.Community;

            var invoiceNumber = $"INV-{DateTime.Now:yyyyMMdd}-{transaction.IdTransaction.Substring(0, Math.Min(8, transaction.IdTransaction.Length)).ToUpper()}";
            var customerName = user?.UserName ?? "Không xác định";
            var customerEmail = user?.Email ?? "";
            var packageName = package?.PackageName ?? "Không xác định";
            var paymentMethod = transaction.PaymentMethod ?? "Không xác định";
            var amount = transaction.Amount;
            var status = transaction.Status ?? "Pending";

            // Company information
            var companyName = "UniJobs";
            var companyAddress = "140 Lê Trọng Tấn, Phường Tây Thạnh, Tp. Hồ Chí Minh";
            var companyPhone = "(028) 1234 5678";
            var companyEmail = "support@unijobs.com";
            var companyTaxCode = "0123456789";

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1f, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Arial"));

                    // Professional Header
                    page.Header()
                        .Background(Colors.Blue.Medium)
                        .Padding(12)
                        .Row(row =>
                        {
                            // Company Info
                            row.RelativeItem().Column(column =>
                            {
                                column.Item().Text(companyName)
                                    .FontSize(18)
                                    .Bold()
                                    .FontColor(Colors.White);

                                column.Item().PaddingTop(2).Text(companyAddress)
                                    .FontSize(8)
                                    .FontColor(Colors.Grey.Lighten2);

                                column.Item().Text($"Điện thoại: {companyPhone} | Email: {companyEmail}")
                                    .FontSize(7)
                                    .FontColor(Colors.Grey.Lighten2);

                                column.Item().Text($"Mã số thuế: {companyTaxCode}")
                                    .FontSize(7)
                                    .FontColor(Colors.Grey.Lighten2);
                            });

                            // Invoice Info Badge
                            row.ConstantItem(100).Background(Colors.White)
                                .Padding(8)
                                .Column(column =>
                                {
                                    column.Item().Text("HÓA ĐƠN")
                                        .FontSize(14)
                                        .Bold()
                                        .AlignCenter()
                                        .FontColor(Colors.Blue.Medium);

                                    column.Item().PaddingTop(4).BorderTop(1).PaddingTop(4);

                                    column.Item().Text($"Số: {invoiceNumber}")
                                        .FontSize(7)
                                        .AlignCenter();

                                    column.Item().PaddingTop(2).Text($"Ngày: {DateTime.Now:dd/MM/yyyy}")
                                        .FontSize(7)
                                        .AlignCenter();
                                });
                        });

                    page.Content()
                        .PaddingVertical(15)
                        .Column(column =>
                        {
                            column.Spacing(15);

                            // Customer Information Card
                            column.Item().Border(1).BorderColor(Colors.Grey.Lighten1)
                                .Background(Colors.Grey.Lighten3)
                                .Padding(15)
                                .Column(customerColumn =>
                                {
                                    customerColumn.Item().Text("THÔNG TIN KHÁCH HÀNG")
                                        .FontSize(11)
                                        .Bold()
                                        .FontColor(Colors.Blue.Darken1);

                                    customerColumn.Item().PaddingTop(10).Column(infoColumn =>
                                    {
                                        infoColumn.Item().Row(row =>
                                        {
                                            row.ConstantItem(110).Text("Tên khách hàng:").FontSize(9).FontColor(Colors.Grey.Darken1);
                                            row.RelativeItem().Text(customerName).Bold().FontSize(9);
                                        });

                                        infoColumn.Item().PaddingTop(5).Row(row =>
                                        {
                                            row.ConstantItem(110).Text("Email:").FontSize(9).FontColor(Colors.Grey.Darken1);
                                            row.RelativeItem().Text(customerEmail).FontSize(9);
                                        });

                                        infoColumn.Item().PaddingTop(5).Row(row =>
                                        {
                                            row.ConstantItem(110).Text("Mã khách hàng:").FontSize(9).FontColor(Colors.Grey.Darken1);
                                            row.RelativeItem().Text(transaction.IdUser).FontFamily("Courier New").FontSize(9);
                                        });

                                        infoColumn.Item().PaddingTop(5).Row(row =>
                                        {
                                            row.ConstantItem(110).Text("Ngày giao dịch:").FontSize(9).FontColor(Colors.Grey.Darken1);
                                            row.RelativeItem().Text(transaction.TransactionDate.ToString("dd/MM/yyyy HH:mm")).FontSize(9);
                                        });
                                    });
                                });

                            // Transaction Info Card
                            column.Item().Border(1).BorderColor(Colors.Grey.Lighten1)
                                .Padding(15)
                                .Column(transactionColumn =>
                                {
                                    transactionColumn.Item().Text("THÔNG TIN GIAO DỊCH")
                                        .FontSize(11)
                                        .Bold()
                                        .FontColor(Colors.Blue.Darken1);

                                    transactionColumn.Item().PaddingTop(10).Row(row =>
                                    {
                                        row.ConstantItem(110).Text("Mã giao dịch:").FontSize(9).FontColor(Colors.Grey.Darken1);
                                        row.RelativeItem().Text(transaction.IdTransaction).FontFamily("Courier New").FontSize(9);
                                    });

                                    transactionColumn.Item().PaddingTop(5).Row(row =>
                                    {
                                        row.ConstantItem(110).Text("Trạng thái:").FontSize(9).FontColor(Colors.Grey.Darken1);
                                        row.RelativeItem().Element(e =>
                                        {
                                            var statusText = GetStatusText(status);
                                            var statusColor = GetStatusColor(status);
                                            e.PaddingHorizontal(8)
                                                .PaddingVertical(2)
                                                .Text(statusText)
                                                .Bold()
                                                .FontSize(9)
                                                .FontColor(statusColor);
                                        });
                                    });
                                });

                            // Items Table
                            column.Item().Column(tableColumn =>
                            {
                                tableColumn.Item().Text("CHI TIẾT DỊCH VỤ")
                                    .FontSize(11)
                                    .Bold()
                                    .FontColor(Colors.Blue.Darken1);

                                tableColumn.Item().PaddingBottom(8);

                                tableColumn.Item().Table(table =>
                                {
                                    table.ColumnsDefinition(columns =>
                                    {
                                        columns.RelativeColumn(3);
                                        columns.RelativeColumn(1);
                                        columns.RelativeColumn(1.2f);
                                    });

                                    // Header Row
                                    table.Header(header =>
                                    {
                                        header.Cell().Element(HeaderCellStyle).Text("Mô tả dịch vụ").Bold();
                                        header.Cell().Element(HeaderCellStyle).AlignCenter().Text("Mã gói").Bold();
                                        header.Cell().Element(HeaderCellStyle).AlignRight().Text("Thành tiền").Bold();
                                    });

                                    // Data Row
                                    table.Cell().Element(BodyCellStyle).Column(column =>
                                    {
                                        column.Item().Text(packageName).Bold().FontSize(10);
                                        column.Item().PaddingTop(3).Text($"Phương thức thanh toán: {paymentMethod}")
                                            .FontSize(8)
                                            .FontColor(Colors.Grey.Darken1);
                                    });

                                    table.Cell().Element(BodyCellStyle).AlignCenter().Text(transaction.IdPackage).FontFamily("Courier New");

                                    table.Cell().Element(BodyCellStyle).AlignRight().Text($"{amount:N0} ₫")
                                        .Bold()
                                        .FontSize(11)
                                        .FontColor(Colors.Blue.Medium);
                                });
                            });

                            // Total Section
                            column.Item().AlignRight().Width(240).Border(2)
                                .BorderColor(Colors.Blue.Medium)
                                .Padding(12)
                                .Column(totalColumn =>
                                {
                                    totalColumn.Item().Row(row =>
                                    {
                                        row.RelativeItem().Text("Tạm tính:").FontSize(9);
                                        row.ConstantItem(90).AlignRight().Text($"{amount:N0} ₫").FontSize(9);
                                    });

                                    totalColumn.Item().PaddingTop(3).Row(row =>
                                    {
                                        row.RelativeItem().Text("VAT (0%):").FontSize(9);
                                        row.ConstantItem(90).AlignRight().Text("0 ₫").FontSize(9);
                                    });

                                    totalColumn.Item().PaddingTop(8).BorderTop(2).BorderColor(Colors.Blue.Medium).PaddingTop(8)
                                        .Row(row =>
                                        {
                                            row.RelativeItem().Text("TỔNG CỘNG:")
                                                .Bold()
                                                .FontSize(12)
                                                .FontColor(Colors.Blue.Darken1);
                                            row.ConstantItem(90).AlignRight().Text($"{amount:N0} ₫")
                                                .Bold()
                                                .FontSize(14)
                                                .FontColor(Colors.Blue.Medium);
                                        });

                                    totalColumn.Item().PaddingTop(8)
                                        .Background(Colors.White)
                                        .Padding(8)
                                        .Text($"Bằng chữ: {NumberToWordsHelper.ConvertNumberToWords(amount)}")
                                        .Italic()
                                        .FontSize(8)
                                        .FontColor(Colors.Grey.Darken1);
                                });
                        });

                    // Footer
                    page.Footer()
                        .BorderTop(1)
                        .BorderColor(Colors.Grey.Lighten1)
                        .PaddingTop(10)
                        .Column(column =>
                        {
                            column.Item().AlignCenter().Text("UniJobs - Hệ thống tuyển dụng thông minh")
                                .FontSize(8)
                                .FontColor(Colors.Grey.Medium);

                            column.Item().PaddingTop(5).AlignCenter().Text("Cảm ơn quý khách đã sử dụng dịch vụ của chúng tôi!")
                                .FontSize(7)
                                .FontColor(Colors.Grey.Lighten1);
                        });
                });
            });

            var pdfBytes = document.GeneratePdf();
            return Task.FromResult(pdfBytes);
        }

        private static IContainer HeaderCellStyle(IContainer container)
        {
            return container
                .Background(Colors.Blue.Medium)
                .Padding(10)
                .Border(1)
                .BorderColor(Colors.Blue.Darken1)
                .DefaultTextStyle(style => style.FontColor(Colors.White));
        }

        private static IContainer BodyCellStyle(IContainer container)
        {
            return container
                .Border(1)
                .BorderColor(Colors.Grey.Lighten2)
                .Padding(10)
                .Background(Colors.White);
        }

        private string GetStatusText(string status)
        {
            return status?.ToLower() switch
            {
                "completed" => "Đã thanh toán",
                "pending" => "Đang chờ",
                "rejected" => "Đã hủy",
                _ => status ?? "Không xác định"
            };
        }

        private Color GetStatusColor(string status)
        {
            return status?.ToLower() switch
            {
                "completed" => Colors.Green.Medium,
                "pending" => Colors.Orange.Medium,
                "rejected" => Colors.Red.Medium,
                _ => Colors.Grey.Medium
            };
        }
    }
}

