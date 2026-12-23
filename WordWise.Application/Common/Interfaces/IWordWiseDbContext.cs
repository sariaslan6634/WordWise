using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WordWise.Domain.Entities;

namespace WordWise.Application.Common.Interfaces
{
    public interface IWordWiseDbContext
    {
        public DbSet<User> Users { get; }
        public DbSet<Word> Words { get;}
        public DbSet<UserWord> UserWords { get;}
        public DbSet<Video> Videos { get; }
        public DbSet<QuizQuestion> QuizQuestions { get; }
        public DbSet<UserQuizAnswer> UserQuizAnswers { get;  }
        public DbSet<UserXpHistory> UserXpHistories { get; }
        public DbSet<VideoCandidate> VideoCandidates { get; }
        public DbSet<UserLoginEvent> UserLoginEvents { get; }
        public DbSet<VideoClip> VideoClips { get; }
        public DbSet<DiscoveredVideo> DiscoveredVideos { get; }
        public DbSet<ClipReport> ClipReports { get; }
        public DbSet<UserClip> UserClips { get; }
        public DbSet<DiscoveryRunLog> DiscoveryRunLogs { get; }
        public DbSet<UserNotification> UserNotifications { get; }
        public DbSet<GameResult> GameResults { get; }
        public DbSet<ParollaGame> ParollaGames { get; }
        public DbSet<WordleGame> WordleGames { get; }

        int SaveChanges();
        Task<int> SaveChangesAsync(CancellationToken cancellationToken);
    }
}
