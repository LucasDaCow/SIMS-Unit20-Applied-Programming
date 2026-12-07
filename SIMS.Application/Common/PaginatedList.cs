namespace SIMS.Application.Common
{
    public class PaginatedList<T> : List<T>
    {
        public int PageIndex { get; }
        public int TotalPages { get; }
        public int TotalCount { get; }
        public int PageSize { get; }
        public PaginatedList(List<T> items, int count, int pageIndex, int pageSize)
        {
            TotalCount = count;
            PageSize = pageSize;
            TotalPages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
            PageIndex = Math.Clamp(pageIndex, 1, TotalPages);
            AddRange(items);
        }
        public bool HasPreviousPage => PageIndex > 1;
        public bool HasNextPage => PageIndex < TotalPages;
        public static PaginatedList<T> Create(IEnumerable<T> source, int pageIndex, int pageSize)
        {
            var list = source as IList<T> ?? source.ToList();
            int count = list.Count;
            int safePageSize = Math.Max(1, pageSize);
            int totalPages = Math.Max(1, (int)Math.Ceiling(count / (double)safePageSize));
            int safePageIndex = Math.Clamp(pageIndex, 1, totalPages);

            var items = list
                .Skip((safePageIndex - 1) * safePageSize)
                .Take(safePageSize)
                .ToList();
            return new PaginatedList<T>(items, count, safePageIndex, safePageSize);
        }
    }
}