using System.Collections.Generic;
using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios
{
    public interface IHuespedRepository : IBaseRepository<Huesped>
    {
        IEnumerable<Huesped> Buscar(string texto);
    }
}