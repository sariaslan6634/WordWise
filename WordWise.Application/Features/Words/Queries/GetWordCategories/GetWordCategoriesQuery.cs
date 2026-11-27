using MediatR;
using Microsoft.EntityFrameworkCore;
using WordWise.Application.Common.Interfaces;

namespace WordWise.Application.Features.Words.Queries.GetWordCategories
{
    public class WordCategoryDto
    {
        /// <summary>Kategori adı; kategorisi olmayan kelimeler için "(none)".</summary>
        public string Name { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public record GetWordCategoriesQuery : IRequest<List<WordCategoryDto>>;

    /// <summary>Admin kelime filtresi için: kategoriler ve her birindeki (silinmemiş) kelime sayısı, çoktan aza.</summary>
    public class GetWordCategoriesQueryHandler(IWordWiseDbContext _context)
        : IRequestHandler<GetWordCategoriesQuery, List<WordCategoryDto>>
    {
        public async Task<List<WordCategoryDto>> Handle(GetWordCategoriesQuery request, CancellationToken cancellationToken)
        {
            var groups = await _context.Words
                .GroupBy(x => x.Category == null || x.Category == "" ? "(none)" : x.Category)
                .Select(g => new WordCategoryDto { Name = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            return groups.OrderByDescending(x => x.Count).ThenBy(x => x.Name).ToList();
        }
    }
}
