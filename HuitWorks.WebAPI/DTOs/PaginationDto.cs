using System.Collections.Generic;

namespace HuitWorks.WebAPI.DTOs
{
    public class PaginationMetadataDto
    {
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }
        public bool HasPreviousPage { get; set; }
        public bool HasNextPage { get; set; }
    }

    public class PagedResponseDto<T>
    {
        public List<T> Items { get; set; } = new();
        public PaginationMetadataDto Pagination { get; set; } = new();
    }
}
