using Sav.Common.Models;
using Sav.Common.Models.SteamApi;
using Sav.Infrastructure.Entities;
using Profile = AutoMapper.Profile;

namespace Sav.Common.Mapping
{
    public class MappingProfile : Profile
    {
        public MappingProfile()
        {
            CreateMap<SteamAchievementViewer.Models.SteamApi.Profile, UserEntity>()
                .ForMember(dest => dest.SteamID, opt => opt.MapFrom(src => src.SteamID))
                .ForMember(dest => dest.OnlineState, opt => opt.MapFrom(src => src.OnlineState))
                .ForMember(dest => dest.StateMessage, opt => opt.MapFrom(src => src.StateMessage))
                .ForMember(dest => dest.PrivacyState, opt => opt.MapFrom(src => src.PrivacyState))
                .ForMember(dest => dest.VisibilityState, opt => opt.MapFrom(src => src.VisibilityState))
                .ForMember(dest => dest.AvatarIcon, opt => opt.MapFrom(src => src.AvatarIcon))
                .ForMember(dest => dest.AvatarMedium, opt => opt.MapFrom(src => src.AvatarMedium))
                .ForMember(dest => dest.AvatarFull, opt => opt.MapFrom(src => src.AvatarFull))
                .ForMember(dest => dest.VacBanned, opt => opt.MapFrom(src => src.VacBanned))
                .ForMember(dest => dest.TradeBanState, opt => opt.MapFrom(src => src.TradeBanState))
                .ForMember(dest => dest.IsLimitedAccount, opt => opt.MapFrom(src => src.IsLimitedAccount))
                .ForMember(dest => dest.CustomURL, opt => opt.MapFrom(src => src.CustomURL))
                .ForMember(dest => dest.MemberSince, opt => opt.MapFrom(src => src.MemberSince))
                .ForMember(dest => dest.HoursPlayed2Wk, opt => opt.MapFrom(src => src.HoursPlayed2Wk))
                .ForMember(dest => dest.Headline, opt => opt.MapFrom(src => src.Headline))
                .ForMember(dest => dest.Location, opt => opt.MapFrom(src => src.Location))
                .ForMember(dest => dest.Realname, opt => opt.MapFrom(src => src.Realname))
                .ForMember(dest => dest.Summary, opt => opt.MapFrom(src => src.Summary))
                .ForMember(dest => dest.UserGames, opt => opt.Ignore())
                .ForMember(dest => dest.UserAchievements, opt => opt.Ignore())
                .ForMember(dest => dest.Inserted, opt => opt.Ignore())
                .ForMember(dest => dest.Updated, opt => opt.Ignore())
                .ForMember(dest => dest.AvatarFrame, opt => opt.Ignore())
                .ForMember(dest => dest.LastAutoUpdateUtc, opt => opt.Ignore())
                .ReverseMap();

            CreateMap<Game, GameEntity>()
                .ForMember(dest => dest.AppID, opt => opt.MapFrom(src => src.AppID))
                .ForMember(dest => dest.Name, opt => opt.MapFrom(src => src.Name))
                .ForMember(dest => dest.Logo, opt => opt.MapFrom(src => src.Logo))
                .ForMember(dest => dest.GameLogoSmall, opt => opt.MapFrom(src => src.GameLogoSmall))
                .ForMember(dest => dest.StoreLink, opt => opt.MapFrom(src => src.StoreLink))
                .ForMember(dest => dest.GlobalStatsLink, opt => opt.MapFrom(src => src.GlobalStatsLink))
                .ForMember(dest => dest.UserGames, opt => opt.Ignore())
                .ForMember(dest => dest.Achievements, opt => opt.Ignore())
                .ForMember(dest => dest.Inserted, opt => opt.Ignore())
                .ForMember(dest => dest.Updated, opt => opt.Ignore())
                .ReverseMap();

            CreateMap<UserEntity, UserGameEntity>()
                .ForMember(dest => dest.UserId, opt => opt.MapFrom(src => src.SteamID64))
                .ForMember(dest => dest.HoursLast2Weeks, opt => opt.Ignore())
                .ForMember(dest => dest.HoursOnRecord, opt => opt.Ignore())
                .ForMember(dest => dest.AppID, opt => opt.Ignore())
                .ForMember(dest => dest.StatsLink, opt => opt.Ignore())
                .ForMember(dest => dest.User, opt => opt.Ignore())
                .ForMember(dest => dest.Game, opt => opt.Ignore())
                .ForMember(dest => dest.UserAchievements, opt => opt.Ignore())
                .ForMember(dest => dest.SyncStatus, opt => opt.Ignore())
                .ForMember(dest => dest.LastSyncedAt, opt => opt.Ignore())
                .ForMember(dest => dest.LastSyncAttemptedAt, opt => opt.Ignore())
                .ForMember(dest => dest.LastSyncError, opt => opt.Ignore())
                .ForMember(dest => dest.LastPlayedAt, opt => opt.Ignore())
                .ForMember(dest => dest.PlayDetectedAt, opt => opt.Ignore())
                .ForSourceMember(src => src.AvatarFrame, opt => opt.DoNotValidate())
                .ReverseMap();

            CreateMap<Game, UserGameEntity>()
                .ForMember(dest => dest.AppID, opt => opt.MapFrom(src => src.AppID))
                .ForMember(dest => dest.StatsLink, opt => opt.MapFrom(src => src.StatsLink))
                .ForMember(dest => dest.HoursLast2Weeks, opt => opt.MapFrom(src => src.HoursLast2Weeks))
                .ForMember(dest => dest.HoursOnRecord, opt => opt.MapFrom(src => src.HoursOnRecord))
                .ForMember(dest => dest.LastPlayedAt, opt => opt.MapFrom(src => src.LastPlayedAt))
                .ForMember(dest => dest.User, opt => opt.Ignore())
                .ForMember(dest => dest.Game, opt => opt.Ignore())
                .ForMember(dest => dest.UserId, opt => opt.Ignore())
                .ForMember(dest => dest.Inserted, opt => opt.Ignore())
                .ForMember(dest => dest.Updated, opt => opt.Ignore())
                .ForMember(dest => dest.UserAchievements, opt => opt.Ignore())
                .ForMember(dest => dest.SyncStatus, opt => opt.Ignore())
                .ForMember(dest => dest.LastSyncedAt, opt => opt.Ignore())
                .ForMember(dest => dest.LastSyncAttemptedAt, opt => opt.Ignore())
                .ForMember(dest => dest.LastSyncError, opt => opt.Ignore())
                .ForMember(dest => dest.PlayDetectedAt, opt => opt.Ignore())
                .ForSourceMember(src => src.Achievements, opt => opt.DoNotValidate())
                .ForSourceMember(src => src.LastPlayedUnixTime, opt => opt.DoNotValidate())
                .ReverseMap();

            CreateMap<UserEntity, List<UserGameEntity>>()
                .ConvertUsing<GenericSingleToListConverter<UserEntity, UserGameEntity>>();

            CreateMap<Achievement, AchievementEntity>()
                .ForMember(dest => dest.AppID, opt => opt.Ignore())
                .ForMember(dest => dest.Name, opt => opt.MapFrom(src => src.Name))
                .ForMember(dest => dest.Description, opt => opt.MapFrom(src => src.Description))
                .ForMember(dest => dest.Percent, opt => opt.MapFrom(src => src.Percent))
                .ForMember(dest => dest.IconOpen, opt => opt.MapFrom(src => src.IconOpen))
                .ForMember(dest => dest.IconClosed, opt => opt.MapFrom(src => src.IconClosed))
                .ForMember(dest => dest.Apiname, opt => opt.MapFrom(src => src.Apiname))
                .ForMember(dest => dest.Updated, opt => opt.Ignore())
                .ForMember(dest => dest.Inserted, opt => opt.Ignore())
                .ForMember(dest => dest.Updated, opt => opt.Ignore())
                .ForMember(dest => dest.Game, opt => opt.Ignore())
                .ForMember(dest => dest.UserAchievements, opt => opt.Ignore())
                .ReverseMap();

            CreateMap<GameEntity, AchievementEntity>()
                .ForMember(dest => dest.AppID, opt => opt.MapFrom(src => src.AppID))
                .ForMember(dest => dest.Game, opt => opt.Ignore())
                .ForMember(dest => dest.Name, opt => opt.Ignore())
                .ForMember(dest => dest.UserAchievements, opt => opt.Ignore())
                .ForMember(dest => dest.IconClosed, opt => opt.Ignore())
                .ForMember(dest => dest.IconOpen, opt => opt.Ignore())
                .ForMember(dest => dest.Apiname, opt => opt.Ignore())
                .ForMember(dest => dest.Description, opt => opt.Ignore())
                .ForMember(dest => dest.Percent, opt => opt.Ignore())
                .ReverseMap();

            CreateMap<GameEntity, List<AchievementEntity>>()
                .ConvertUsing<GenericSingleToListConverter<GameEntity, AchievementEntity>>();

            CreateMap<AchievementEntity, AchievementComposite>()
                .ForMember(dest => dest.Name, opt => opt.MapFrom(src => src.Name))
                .ForMember(dest => dest.Description, opt => opt.MapFrom(src => src.Description))
                .ForMember(dest => dest.Percent, opt => opt.MapFrom(src => src.Percent))
                .ForMember(dest => dest.IconOpen, opt => opt.MapFrom(src => src.IconOpen))
                .ForMember(dest => dest.IconClosed, opt => opt.MapFrom(src => src.IconClosed))
                .ForMember(dest => dest.Apiname, opt => opt.MapFrom(src => src.Apiname))
                .ForMember(dest => dest.GameIcon, opt => opt.Ignore())
                .ForMember(dest => dest.GlobalStatsLink, opt => opt.Ignore())
                .ForMember(dest => dest.Unlocked, opt => opt.Ignore())
                .ForMember(dest => dest.UnlockTime, opt => opt.Ignore())
                .ReverseMap();

            CreateMap<GameEntity, AchievementComposite>()
                .ForMember(dest => dest.GameName, opt => opt.MapFrom(src => src.Name))
                .ForMember(dest => dest.GameIcon, opt => opt.MapFrom(src => src.GameIcon))
                .ForMember(dest => dest.Unlocked, opt => opt.Ignore())
                .ForMember(dest => dest.UnlockTime, opt => opt.Ignore())
                .ForMember(dest => dest.Description, opt => opt.Ignore())
                .ForMember(dest => dest.Percent, opt => opt.Ignore())
                .ForMember(dest => dest.IconOpen, opt => opt.Ignore())
                .ForMember(dest => dest.IconClosed, opt => opt.Ignore())
                .ForMember(dest => dest.Apiname, opt => opt.Ignore())
                .ReverseMap();

            CreateMap<GameEntity, List<AchievementComposite>>()
                .ConvertUsing<GenericSingleToListConverter<GameEntity, AchievementComposite>>();

            CreateMap<EntityComposite, AchievementComposite>()
                .ForMember(dest => dest.AppID, opt => opt.MapFrom(src => src.Game.AppID))
                .ForMember(dest => dest.GameName, opt => opt.MapFrom(src => src.Game.Name))
                .ForMember(dest => dest.Name, opt => opt.MapFrom(src => src.Achievement.Name))
                .ForMember(dest => dest.Description, opt => opt.MapFrom(src => src.Achievement.Description))
                .ForMember(dest => dest.Percent, opt => opt.MapFrom(src => src.Achievement.Percent))
                .ForMember(dest => dest.IconOpen, opt => opt.MapFrom(src => src.Achievement.IconOpen))
                .ForMember(dest => dest.IconClosed, opt => opt.MapFrom(src => src.Achievement.IconClosed))
                .ForMember(dest => dest.Apiname, opt => opt.MapFrom(src => src.Achievement.Apiname))
                .ForMember(dest => dest.GameIcon, opt => opt.MapFrom(src => src.Game.GameIcon))
                .ForMember(dest => dest.GlobalStatsLink, opt => opt.MapFrom(src => src.Game.GlobalStatsLink))
                .ForMember(dest => dest.Unlocked, opt => opt.MapFrom(src => src.UserAchievement != null))
                .ForMember(dest => dest.UnlockTime, opt => opt.MapFrom(src => src.UserAchievement != null ? src.UserAchievement.UnlockTime : default))
                .ReverseMap();
        }
    }
}
