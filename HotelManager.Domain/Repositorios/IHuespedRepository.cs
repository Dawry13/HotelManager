using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios;

public interface IHuespedRepository : IBaseRepository<Huesped>
{
    Task<Huesped> GetByDocumentoAsync(string documento);
}
