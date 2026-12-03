using System;
using System.Collections.Generic;
using System.Text;

namespace WidgetPoC
{
    public sealed class PurdueLogo
    {
        public int Id { get; set; }

        public string? Uuid { get; set; }

        public string? Title { get; set; }
        public string? MimeType { get; set; }

        public string? Caption { get; set; }
        public string? Description { get; set; }
        public string? Alt { get; set; }

        public int? PreviewId { get; set; }

        public string? Url { get; set; }
        public string? Srcset { get; set; }
        public string? Sizes { get; set; }

        public string? OriginalName { get; set; }
        public string? PhotoCredit { get; set; }
    }
}
