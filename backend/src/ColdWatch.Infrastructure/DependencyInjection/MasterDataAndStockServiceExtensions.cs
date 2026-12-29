using ColdWatch.Application.MasterData.Interfaces;
using ColdWatch.Application.MasterData.Services;
using ColdWatch.Application.Stock.Interfaces;
using ColdWatch.Application.Stock.Services;
using ColdWatch.Infrastructure.Persistence;
using ColdWatch.Infrastructure.Repositories.MasterData;
using ColdWatch.Infrastructure.Repositories.Stock;
using Dapper;
using Microsoft.Extensions.DependencyInjection;

namespace ColdWatch.Infrastructure.DependencyInjection;

public static class MasterDataAndStockServiceExtensions
{
    public static IServiceCollection AddMasterDataAndStock(this IServiceCollection services)
    {
        SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());
        SqlMapper.AddTypeHandler(new DateTimeOffsetTypeHandler());

        services.AddScoped<ILocationRepository, LocationRepository>();
        services.AddScoped<IStorageRoomRepository, StorageRoomRepository>();
        services.AddScoped<IRoomRequirementRepository, RoomRequirementRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IStockMovementRepository, StockMovementRepository>();
        services.AddScoped<MasterDataService>();
        services.AddScoped<StockService>();
        return services;
    }
}
