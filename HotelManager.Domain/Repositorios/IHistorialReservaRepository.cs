using System.Collections.Generic;
using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios
{
    public interface IHistorialReservaRepository : IBaseRepository<HistorialReserva>
    {
        IEnumerable<HistorialReserva> GetByReserva(int idReserva);
    }
}
