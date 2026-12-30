using ColdWatch.Application.Common.Interfaces;
using ColdWatch.Application.MasterData.Interfaces;
using ColdWatch.Domain.Entities;
using ColdWatch.Domain.Exceptions;
using Dapper;
using Npgsql;

namespace ColdWatch.Infrastructure.Repositories.MasterData;

public class ProductRepository(IDbConnectionFactory f) : IProductRepository
{
    const string Cols = "id, name, unit, min_temp_c, max_temp_c, min_humidity, max_humidity, is_active";
    public async Task<IReadOnlyList<Product>> ListAsync(bool activeOnly = false)
    {
        using var c = await f.CreateOpenConnectionAsync();
        return (await c.QueryAsync<Product>($"SELECT {Cols} FROM product WHERE (@activeOnly = false OR is_active) ORDER BY name", new { activeOnly })).AsList();
    }
    public async Task<Product?> GetAsync(int id)
    { using var c = await f.CreateOpenConnectionAsync(); return await c.QuerySingleOrDefaultAsync<Product>($"SELECT {Cols} FROM product WHERE id=@id", new { id }); }

    public async Task<int> InsertAsync(Product p)
    {
        using var c = await f.CreateOpenConnectionAsync();
        try
        {
            return await c.ExecuteScalarAsync<int>(@"INSERT INTO product (name,unit,min_temp_c,max_temp_c,min_humidity,max_humidity,is_active)
              VALUES (@Name,@Unit,@MinTempC,@MaxTempC,@MinHumidity,@MaxHumidity,@IsActive) RETURNING id", p);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        { throw new ConflictException($"Product '{p.Name}' already exists"); }
    }
    public async Task<bool> UpdateAsync(Product p)
    {
        using var c = await f.CreateOpenConnectionAsync();
        try
        {
            return await c.ExecuteAsync(@"UPDATE product SET name=@Name, unit=@Unit, min_temp_c=@MinTempC, max_temp_c=@MaxTempC,
              min_humidity=@MinHumidity, max_humidity=@MaxHumidity, is_active=@IsActive WHERE id=@Id", p) == 1;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        { throw new ConflictException($"Product '{p.Name}' already exists"); }
    }
}
