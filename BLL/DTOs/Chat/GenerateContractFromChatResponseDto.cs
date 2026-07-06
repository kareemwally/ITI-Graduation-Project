namespace BLL.DTOs.Chat
{
    public class GenerateContractFromChatResponseDto
    {
        public int OrderId { get; set; }
        public int ChatId { get; set; }
        public string RedirectUrl { get; set; } = null!;
    }
}
