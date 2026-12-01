using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using HotelManager.Domain.Repositorios;

namespace HotelManager.Data.Base
{
    public abstract class BaseRepository<T> : IBaseRepository<T> where T : class
    {
        protected readonly string ConnectionString = Conexion.Cadena;

        protected abstract string TableName { get; }
        protected abstract string KeyColumn { get; }
        protected abstract T Map(IDataRecord r);

        public abstract int Add(T entity);
        public abstract bool Update(T entity);

        public virtual IEnumerable<T> GetAll()
            => Query($"SELECT * FROM {TableName}");

        public virtual T GetById(int id)
        {
            foreach (var e in Query($"SELECT * FROM {TableName} WHERE {KeyColumn} = @id",
                                    new SqlParameter("@id", id)))
                return e;
            return null;
        }

        public virtual bool Delete(int id)
            => Execute($"DELETE FROM {TableName} WHERE {KeyColumn} = @id",
                       new SqlParameter("@id", id)) > 0;

        protected List<T> Query(string sql, params SqlParameter[] parameters)
        {
            var list = new List<T>();
            using (var cn = new SqlConnection(ConnectionString))
            using (var cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.AddRange(parameters);
                cn.Open();
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) list.Add(Map(r));
            }
            return list;
        }

        protected int Execute(string sql, params SqlParameter[] parameters)
        {
            using (var cn = new SqlConnection(ConnectionString))
            using (var cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.AddRange(parameters);
                cn.Open();
                return cmd.ExecuteNonQuery();
            }
        }

        protected object Scalar(string sql, params SqlParameter[] parameters)
        {
            using (var cn = new SqlConnection(ConnectionString))
            using (var cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.AddRange(parameters);
                cn.Open();
                return cmd.ExecuteScalar();
            }
        }

        protected static object DbVal(object v) => v ?? DBNull.Value;

        // En la base de datos los estados se guardan como texto: 'activo' / 'inactivo'.
        protected static string EstadoTexto(bool activo) => activo ? "activo" : "inactivo";

        protected static bool EsActivo(object valor)
            => string.Equals(Convert.ToString(valor), "activo", StringComparison.OrdinalIgnoreCase);

        protected static string Texto(IDataRecord r, string columna)
            => r[columna] == DBNull.Value ? null : Convert.ToString(r[columna]);

        protected static int? EnteroNulo(IDataRecord r, string columna)
            => r[columna] == DBNull.Value ? (int?)null : Convert.ToInt32(r[columna]);

    }
}