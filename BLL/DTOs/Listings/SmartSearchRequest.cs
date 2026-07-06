namespace BLL.DTOs.Listings
{
    /// <summary>
    /// Body of the AI smart-search endpoint: a free-text (Arabic or English) prompt describing
    /// what the buyer wants (material, quantity, price, location, ...). The AI turns it into the
    /// structured filters the classic search runs.
    /// </summary>
    public class SmartSearchRequest
    {
        public string Query { get; set; } = string.Empty;
    }
}
