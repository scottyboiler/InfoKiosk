using System;
using System.Collections.Generic;
using System.Text;

namespace WidgetPoC
{
    public sealed class PurdueScheduleResponse
    {
        public List<PurdueGame>? Data { get; set; }

        public PurduePaginationMeta? Meta { get; set; }
    }

    public sealed class PurduePaginationMeta
    {
        public int CurrentPage { get; set; }

        public int LastPage { get; set; }

        public int PerPage { get; set; }

        public int Total { get; set; }

        public int? From { get; set; }

        public int? To { get; set; }
    }
}
