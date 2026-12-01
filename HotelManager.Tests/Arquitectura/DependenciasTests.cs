using System.Linq;
using System.Reflection;
using HotelManager.Business.Services;
using HotelManager.Domain.Entities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HotelManager.Tests.Arquitectura
{
    /// <summary>
    /// Verifica la direccion de las dependencias despues del refactor:
    /// Domain no depende de nadie y Business no conoce la persistencia.
    /// </summary>
    [TestClass]
    public class DependenciasTests
    {
        private static string[] Referencias(Assembly a)
            => a.GetReferencedAssemblies().Select(r => r.Name).ToArray();

        [TestMethod]
        public void Domain_no_referencia_otros_proyectos_ni_ADO_NET()
        {
            var refs = Referencias(typeof(Reserva).Assembly);
            CollectionAssert.DoesNotContain(refs, "HotelManager.Data");
            CollectionAssert.DoesNotContain(refs, "HotelManager.Business");
            CollectionAssert.DoesNotContain(refs, "System.Data");
        }

        [TestMethod]
        public void Business_no_referencia_HotelManager_Data()
        {
            var refs = Referencias(typeof(ReservaService).Assembly);
            CollectionAssert.DoesNotContain(refs, "HotelManager.Data");
            CollectionAssert.Contains(refs, "HotelManager.Domain");
        }

        [TestMethod]
        public void Los_puertos_de_repositorio_viven_en_el_dominio()
        {
            Assert.AreEqual("HotelManager.Domain",
                typeof(HotelManager.Domain.Repositorios.IReservaRepository).Assembly.GetName().Name);
        }
    }
}
