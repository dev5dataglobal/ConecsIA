using System.Text.RegularExpressions;
using ApiConecsia.Helpers;
using ApiConecsia.Services;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Seguridad;
using ConecsIA.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static ApiConecsia.Services.ReglasAcceso;

namespace ApiConecsia.Controllers;

/// <summary>
/// Módulos Vehículos y Dispositivos (gestión de solicitudes de acceso). No es un flujo aparte: cada solicitud es una fila de
/// <c>autorizacion_objeto</c> dentro de un registro de acceso de la persona y se crea y decide con el mismo núcleo que usa
/// Control de accesos (<see cref="SolicitarObjetoAsync"/> y <see cref="DecidirObjetoAsync(AutorizacionObjeto, string, string?, CancellationToken)"/>),
/// por eso lo que se haga en un módulo se ve de inmediato en el otro y no se duplican solicitudes.
/// Permisos (Propuesta, D-73): consultar = módulo·Consultar; solicitar y reenviar = módulo·Añadir; aprobar, rechazar y revocar =
/// Autorizaciones·Editar más acceso al módulo del objeto (igual que en Control de accesos). Alcance por sedes de la membresía.
/// </summary>
public sealed partial class AccesosController
{
    private const string DispositivoObjeto = "Dispositivo";

    // ---------- Vehículos ----------

    /// <summary>Vehículos con su persona asociada y el estado de su solicitud de acceso más reciente.</summary>
    /// <param name="buscar">Placa (parcial, sin espacios ni guiones), marca, modelo, nombre o documento de la persona.</param>
    /// <param name="estado">Pendiente | Aprobada | Rechazada | Revocada | SinSolicitud.</param>
    /// <param name="incluirInactivos">Incluye vehículos inactivos o desvinculados de la persona.</param>
    [HttpGet("/api/vehiculos")]
    [RequiereModulo(CodigosModulo.Vehiculos, AccionModulo.Consultar)]
    public Task<ActionResult<PaginaObjetosGestionDto>> ListarVehiculos([FromQuery] string? buscar, [FromQuery] string? estado, [FromQuery] bool incluirInactivos = false,
        [FromQuery] int pagina = 1, [FromQuery] int tamano = 20, CancellationToken ct = default) =>
        ListarObjetosAsync(Vehiculo, buscar, estado, incluirInactivos, pagina, tamano, ct);

    /// <summary>Historial de solicitudes del vehículo con esta persona (la más reciente primero), con sus transiciones.</summary>
    [HttpGet("/api/vehiculos/{idVehiculo:int}/personas/{idPersona:int}/solicitudes")]
    [RequiereModulo(CodigosModulo.Vehiculos, AccionModulo.Consultar)]
    public Task<ActionResult<List<SolicitudObjetoDto>>> SolicitudesVehiculo(int idVehiculo, int idPersona, CancellationToken ct) =>
        SolicitudesObjetoAsync(Vehiculo, idVehiculo, idPersona, ct);

    /// <summary>Registros de acceso activos de la persona a los que se puede agregar la solicitud del vehículo.</summary>
    [HttpGet("/api/vehiculos/{idVehiculo:int}/personas/{idPersona:int}/registros-disponibles")]
    [RequiereModulo(CodigosModulo.Vehiculos, AccionModulo.Anadir)]
    public Task<ActionResult<List<RegistroDisponibleDto>>> RegistrosDisponiblesVehiculo(int idVehiculo, int idPersona, CancellationToken ct) =>
        RegistrosDisponiblesAsync(Vehiculo, idVehiculo, idPersona, ct);

    /// <summary>Solicita el acceso del vehículo dentro de un registro de acceso activo de la persona (queda Pendiente).</summary>
    /// <response code="201">Solicitud creada; aparece también en el detalle del registro en Control de accesos.</response>
    /// <response code="409">El vehículo ya tiene una solicitud activa en ese registro, o el registro no está activo.</response>
    [HttpPost("/api/vehiculos/{idVehiculo:int}/personas/{idPersona:int}/solicitudes")]
    [RequiereModulo(CodigosModulo.Vehiculos, AccionModulo.Anadir)]
    public Task<ActionResult<SolicitudObjetoDto>> SolicitarVehiculo(int idVehiculo, int idPersona, [FromBody] SolicitudObjetoEntrada request, CancellationToken ct) =>
        SolicitarDesdeModuloAsync(Vehiculo, idVehiculo, idPersona, request, ct);

    [HttpPost("/api/vehiculos/solicitudes/{idSolicitud:int}/aprobar")]
    [RequiereModulo(CodigosModulo.Autorizaciones, AccionModulo.Editar)]
    public Task<ActionResult<SolicitudObjetoDto>> AprobarVehiculo(int idSolicitud, [FromBody] DecisionAccesoEntrada request, CancellationToken ct) =>
        DecidirDesdeModuloAsync(Vehiculo, idSolicitud, "Aprobar", request.Motivo, ct);

    [HttpPost("/api/vehiculos/solicitudes/{idSolicitud:int}/rechazar")]
    [RequiereModulo(CodigosModulo.Autorizaciones, AccionModulo.Editar)]
    public Task<ActionResult<SolicitudObjetoDto>> RechazarVehiculo(int idSolicitud, [FromBody] DecisionAccesoEntrada request, CancellationToken ct) =>
        DecidirDesdeModuloAsync(Vehiculo, idSolicitud, "Rechazar", request.Motivo, ct);

    [HttpPost("/api/vehiculos/solicitudes/{idSolicitud:int}/revocar")]
    [RequiereModulo(CodigosModulo.Autorizaciones, AccionModulo.Editar)]
    public Task<ActionResult<SolicitudObjetoDto>> RevocarVehiculo(int idSolicitud, [FromBody] DecisionAccesoEntrada request, CancellationToken ct) =>
        DecidirDesdeModuloAsync(Vehiculo, idSolicitud, "Revocar", request.Motivo, ct);

    /// <summary>Reenvía una solicitud revocada: crea una nueva Pendiente (vinculada a la anterior, que no cambia).</summary>
    [HttpPost("/api/vehiculos/solicitudes/{idSolicitud:int}/reenviar")]
    [RequiereModulo(CodigosModulo.Vehiculos, AccionModulo.Anadir)]
    public Task<ActionResult<SolicitudObjetoDto>> ReenviarVehiculo(int idSolicitud, [FromBody] ReenvioObjetoEntrada request, CancellationToken ct) =>
        ReenviarDesdeModuloAsync(Vehiculo, idSolicitud, request, ct);

    // ---------- Dispositivos ----------

    /// <summary>Dispositivos con su persona responsable y el estado de su solicitud de acceso más reciente.</summary>
    /// <param name="buscar">Marca, modelo, serial, identificador, tipo, nombre o documento de la persona.</param>
    /// <param name="estado">Pendiente | Aprobada | Rechazada | Revocada | SinSolicitud.</param>
    /// <param name="incluirInactivos">Incluye dispositivos inactivos.</param>
    [HttpGet("/api/dispositivos")]
    [RequiereModulo(CodigosModulo.Dispositivos, AccionModulo.Consultar)]
    public Task<ActionResult<PaginaObjetosGestionDto>> ListarDispositivos([FromQuery] string? buscar, [FromQuery] string? estado, [FromQuery] bool incluirInactivos = false,
        [FromQuery] int pagina = 1, [FromQuery] int tamano = 20, CancellationToken ct = default) =>
        ListarObjetosAsync(DispositivoObjeto, buscar, estado, incluirInactivos, pagina, tamano, ct);

    [HttpGet("/api/dispositivos/{idDispositivo:int}/solicitudes")]
    [RequiereModulo(CodigosModulo.Dispositivos, AccionModulo.Consultar)]
    public Task<ActionResult<List<SolicitudObjetoDto>>> SolicitudesDispositivo(int idDispositivo, CancellationToken ct) =>
        SolicitudesObjetoAsync(DispositivoObjeto, idDispositivo, null, ct);

    [HttpGet("/api/dispositivos/{idDispositivo:int}/registros-disponibles")]
    [RequiereModulo(CodigosModulo.Dispositivos, AccionModulo.Anadir)]
    public Task<ActionResult<List<RegistroDisponibleDto>>> RegistrosDisponiblesDispositivo(int idDispositivo, CancellationToken ct) =>
        RegistrosDisponiblesAsync(DispositivoObjeto, idDispositivo, null, ct);

    [HttpPost("/api/dispositivos/{idDispositivo:int}/solicitudes")]
    [RequiereModulo(CodigosModulo.Dispositivos, AccionModulo.Anadir)]
    public Task<ActionResult<SolicitudObjetoDto>> SolicitarDispositivo(int idDispositivo, [FromBody] SolicitudObjetoEntrada request, CancellationToken ct) =>
        SolicitarDesdeModuloAsync(DispositivoObjeto, idDispositivo, null, request, ct);

    [HttpPost("/api/dispositivos/solicitudes/{idSolicitud:int}/aprobar")]
    [RequiereModulo(CodigosModulo.Autorizaciones, AccionModulo.Editar)]
    public Task<ActionResult<SolicitudObjetoDto>> AprobarDispositivo(int idSolicitud, [FromBody] DecisionAccesoEntrada request, CancellationToken ct) =>
        DecidirDesdeModuloAsync(DispositivoObjeto, idSolicitud, "Aprobar", request.Motivo, ct);

    [HttpPost("/api/dispositivos/solicitudes/{idSolicitud:int}/rechazar")]
    [RequiereModulo(CodigosModulo.Autorizaciones, AccionModulo.Editar)]
    public Task<ActionResult<SolicitudObjetoDto>> RechazarDispositivo(int idSolicitud, [FromBody] DecisionAccesoEntrada request, CancellationToken ct) =>
        DecidirDesdeModuloAsync(DispositivoObjeto, idSolicitud, "Rechazar", request.Motivo, ct);

    [HttpPost("/api/dispositivos/solicitudes/{idSolicitud:int}/revocar")]
    [RequiereModulo(CodigosModulo.Autorizaciones, AccionModulo.Editar)]
    public Task<ActionResult<SolicitudObjetoDto>> RevocarDispositivo(int idSolicitud, [FromBody] DecisionAccesoEntrada request, CancellationToken ct) =>
        DecidirDesdeModuloAsync(DispositivoObjeto, idSolicitud, "Revocar", request.Motivo, ct);

    [HttpPost("/api/dispositivos/solicitudes/{idSolicitud:int}/reenviar")]
    [RequiereModulo(CodigosModulo.Dispositivos, AccionModulo.Anadir)]
    public Task<ActionResult<SolicitudObjetoDto>> ReenviarDispositivo(int idSolicitud, [FromBody] ReenvioObjetoEntrada request, CancellationToken ct) =>
        ReenviarDesdeModuloAsync(DispositivoObjeto, idSolicitud, request, ct);

    // ---------- Implementación común ----------

    /// <summary>Fila base de la consulta (antes de paginar). Se proyecta en SQL; el estado es el de la solicitud más reciente.</summary>
    private sealed class FilaObjeto
    {
        public int IdObjeto { get; init; }
        public int IdPersona { get; init; }
        public string Nombres { get; init; } = "";
        public string Apellidos { get; init; } = "";
        public string Documento { get; init; } = "";
        public bool PersonaActiva { get; init; }
        public bool Activo { get; init; }
        public string? Placa { get; init; }
        public string? TipoVehiculo { get; init; }
        public string? Relacion { get; init; }
        public int? IdTipoDispositivo { get; init; }
        public string? TipoDispositivo { get; init; }
        public string? CodigoIdentificador { get; init; }
        public string? Serial { get; init; }
        public string? Descripcion { get; init; }
        public string? Marca { get; init; }
        public string? Modelo { get; init; }
        public string? Color { get; init; }
        public int? IdUltima { get; init; }
        public string? UltimoEstado { get; init; }
    }

    private async Task<ActionResult<PaginaObjetosGestionDto>> ListarObjetosAsync(string tipo, string? buscar, string? estado, bool incluirInactivos, int pagina, int tamano, CancellationToken ct)
    {
        pagina = Math.Max(1, pagina);
        tamano = Math.Clamp(tamano, 1, 100);
        var alcance = await SedesAlcanceAsync(ct);
        var texto = Limpiar(buscar);
        var patron = texto is null ? null : $"%{texto.ToUpperInvariant()}%";
        var compacto = texto is null ? null : Regex.Replace(texto.ToUpperInvariant(), "[^A-Z0-9]", "");
        var patronCompacto = string.IsNullOrEmpty(compacto) ? null : $"%{compacto}%";
        var solicitudes = Db.AutorizacionesObjeto.AsNoTracking().Where(o => alcance == null || alcance.Contains(o.IdSede));

        IQueryable<FilaObjeto> query;
        if (tipo == Vehiculo)
        {
            query = from pv in Db.PersonasVehiculos.AsNoTracking()
                    join v in Db.Vehiculos on pv.IdVehiculo equals v.IdVehiculo
                    join p in Db.Personas on pv.IdPersona equals p.IdPersona
                    where incluirInactivos || (pv.Activo && v.Activo)
                    where patron == null
                        || (patronCompacto != null && EF.Functions.ILike(v.PlacaNormalizada, patronCompacto))
                        || EF.Functions.ILike(v.Marca ?? "", patron) || EF.Functions.ILike(v.Modelo ?? "", patron)
                        || EF.Functions.ILike(p.Nombres + " " + p.Apellidos, patron) || EF.Functions.ILike(p.NumeroDocumentoNormalizado, patron)
                    orderby v.Placa, p.Nombres, p.Apellidos
                    select new FilaObjeto
                    {
                        IdObjeto = v.IdVehiculo, IdPersona = p.IdPersona, Nombres = p.Nombres, Apellidos = p.Apellidos, Documento = p.NumeroDocumento,
                        PersonaActiva = p.Activo, Activo = pv.Activo && v.Activo, Placa = v.Placa, TipoVehiculo = v.Tipo, Relacion = pv.Relacion,
                        Marca = v.Marca, Modelo = v.Modelo, Color = v.Color,
                        IdUltima = solicitudes.Where(o => o.TipoObjeto == Vehiculo && o.IdVehiculo == v.IdVehiculo && o.IdPersona == p.IdPersona)
                            .OrderByDescending(o => o.IdAutorizacionObjeto).Select(o => (int?)o.IdAutorizacionObjeto).FirstOrDefault(),
                        UltimoEstado = solicitudes.Where(o => o.TipoObjeto == Vehiculo && o.IdVehiculo == v.IdVehiculo && o.IdPersona == p.IdPersona)
                            .OrderByDescending(o => o.IdAutorizacionObjeto).Select(o => o.Estado).FirstOrDefault(),
                    };
        }
        else
        {
            query = from d in Db.Dispositivos.AsNoTracking()
                    join p in Db.Personas on d.IdPersonaResponsable equals p.IdPersona
                    join t in Db.TiposDispositivo on d.IdTipoDispositivo equals t.IdTipoDispositivo
                    where incluirInactivos || d.Activo
                    where patron == null
                        || EF.Functions.ILike(d.Marca ?? "", patron) || EF.Functions.ILike(d.Modelo ?? "", patron) || EF.Functions.ILike(d.CodigoIdentificador, patron)
                        || (patronCompacto != null && EF.Functions.ILike(d.SerialNormalizado ?? "", patronCompacto)) || EF.Functions.ILike(t.Nombre, patron)
                        || EF.Functions.ILike(p.Nombres + " " + p.Apellidos, patron) || EF.Functions.ILike(p.NumeroDocumentoNormalizado, patron)
                    orderby t.Nombre, d.CodigoIdentificador
                    select new FilaObjeto
                    {
                        IdObjeto = d.IdDispositivo, IdPersona = p.IdPersona, Nombres = p.Nombres, Apellidos = p.Apellidos, Documento = p.NumeroDocumento,
                        PersonaActiva = p.Activo, Activo = d.Activo, IdTipoDispositivo = t.IdTipoDispositivo, TipoDispositivo = t.Nombre,
                        CodigoIdentificador = d.CodigoIdentificador, Serial = d.Serial, Descripcion = d.Descripcion, Marca = d.Marca, Modelo = d.Modelo, Color = d.Color,
                        IdUltima = solicitudes.Where(o => o.TipoObjeto == DispositivoObjeto && o.IdDispositivo == d.IdDispositivo && o.IdPersona == p.IdPersona)
                            .OrderByDescending(o => o.IdAutorizacionObjeto).Select(o => (int?)o.IdAutorizacionObjeto).FirstOrDefault(),
                        UltimoEstado = solicitudes.Where(o => o.TipoObjeto == DispositivoObjeto && o.IdDispositivo == d.IdDispositivo && o.IdPersona == p.IdPersona)
                            .OrderByDescending(o => o.IdAutorizacionObjeto).Select(o => o.Estado).FirstOrDefault(),
                    };
        }

        // Indicadores: cuántos objetos hay en cada estado con el texto buscado (sin aplicar el filtro de estado).
        var porEstado = (await query.GroupBy(x => x.UltimoEstado).Select(g => new { g.Key, Total = g.Count() }).ToListAsync(ct))
            .ToDictionary(x => x.Key ?? EstadoAccesoObjeto.SinSolicitud, x => x.Total);

        if (Limpiar(estado) is { } e)
            query = e == EstadoAccesoObjeto.SinSolicitud ? query.Where(x => x.UltimoEstado == null) : query.Where(x => x.UltimoEstado == e);
        var total = await query.CountAsync(ct);
        var filas = await query.Skip((pagina - 1) * tamano).Take(tamano).ToListAsync(ct);

        var idsUltimas = filas.Where(x => x.IdUltima != null).Select(x => x.IdUltima!.Value).ToList();
        var ultimas = await (from o in Db.AutorizacionesObjeto.AsNoTracking()
                             join s in Db.Sedes on o.IdSede equals s.IdSede
                             where idsUltimas.Contains(o.IdAutorizacionObjeto)
                             select new
                             {
                                 o.IdAutorizacionObjeto, o.IdAutorizacion, o.FechaFin, o.SolicitadoEn, o.DecididoEn, o.MotivoDecision, s.ZonaHoraria, Sede = s.Nombre,
                                 Area = Db.Areas.Where(a => a.IdArea == o.IdArea).Select(a => a.Nombre).FirstOrDefault(),
                                 EstadoRegistro = Db.Autorizaciones.Where(a => a.IdAutorizacion == o.IdAutorizacion).Select(a => a.Estado).FirstOrDefault(),
                             }).ToDictionaryAsync(x => x.IdAutorizacionObjeto, ct);
        var idsObjeto = filas.Select(x => x.IdObjeto).Distinct().ToList();
        var idsPersona = filas.Select(x => x.IdPersona).Distinct().ToList();
        var conteos = (await solicitudes
                .Where(o => o.TipoObjeto == tipo && idsPersona.Contains(o.IdPersona) && idsObjeto.Contains(tipo == Vehiculo ? o.IdVehiculo!.Value : o.IdDispositivo!.Value))
                .GroupBy(o => new { IdObjeto = tipo == Vehiculo ? o.IdVehiculo!.Value : o.IdDispositivo!.Value, o.IdPersona })
                .Select(g => new { g.Key.IdObjeto, g.Key.IdPersona, Total = g.Count() }).ToListAsync(ct))
            .ToDictionary(x => (x.IdObjeto, x.IdPersona), x => x.Total);
        var dentro = (await EntradasObjetoAbiertas()
                .Where(m => m.TipoObjeto == tipo && idsObjeto.Contains(tipo == Vehiculo ? m.IdVehiculo!.Value : m.IdDispositivo!.Value))
                .Select(m => tipo == Vehiculo ? m.IdVehiculo!.Value : m.IdDispositivo!.Value).ToListAsync(ct)).ToHashSet();

        var ahora = DateTime.UtcNow;
        var registros = filas.Select(f =>
        {
            var ultima = f.IdUltima is int iu ? ultimas.GetValueOrDefault(iu) : null;
            return new ObjetoGestionDto
            {
                TipoObjeto = tipo, IdObjeto = f.IdObjeto, IdPersona = f.IdPersona, Persona = $"{f.Nombres} {f.Apellidos}", DocumentoPersona = f.Documento,
                PersonaActiva = f.PersonaActiva, Activo = f.Activo, Placa = f.Placa, TipoVehiculo = f.TipoVehiculo, Relacion = f.Relacion,
                IdTipoDispositivo = f.IdTipoDispositivo, TipoDispositivo = f.TipoDispositivo, CodigoIdentificador = f.CodigoIdentificador, Serial = f.Serial,
                Descripcion = f.Descripcion, Marca = f.Marca, Modelo = f.Modelo, Color = f.Color,
                Estado = f.UltimoEstado ?? EstadoAccesoObjeto.SinSolicitud, IdAutorizacionObjeto = f.IdUltima, IdAutorizacion = ultima?.IdAutorizacion,
                Vencida = f.UltimoEstado == Aprobada && ultima is not null && ultima.FechaFin < DateOnly.FromDateTime(ReglasAutorizacion.HoraLocal(ahora, ultima.ZonaHoraria)),
                EstadoRegistro = ultima?.EstadoRegistro, Sede = ultima?.Sede, Area = ultima?.Area, SolicitadoEn = ultima?.SolicitadoEn, DecididoEn = ultima?.DecididoEn,
                MotivoDecision = ultima?.MotivoDecision, Solicitudes = conteos.GetValueOrDefault((f.IdObjeto, f.IdPersona)), Dentro = dentro.Contains(f.IdObjeto),
            };
        }).ToList();
        return Ok(new PaginaObjetosGestionDto { Registros = registros, Total = total, Pagina = pagina, Tamano = tamano, PorEstado = porEstado });
    }

    /// <summary>Persona del objeto: en vehículos, la indicada si tiene (o tuvo) vínculo; en dispositivos, su responsable. null = no existe.</summary>
    private async Task<int?> PersonaDelObjetoAsync(string tipo, int idObjeto, int? idPersona, CancellationToken ct) =>
        tipo == Vehiculo
            ? await Db.PersonasVehiculos.AsNoTracking().Where(x => x.IdVehiculo == idObjeto && x.IdPersona == idPersona).Select(x => (int?)x.IdPersona).FirstOrDefaultAsync(ct)
            : await Db.Dispositivos.AsNoTracking().Where(x => x.IdDispositivo == idObjeto).Select(x => (int?)x.IdPersonaResponsable).FirstOrDefaultAsync(ct);

    private static string NoExiste(string tipo) => tipo == Vehiculo
        ? "El vehículo no existe en tu organización o no está asociado a esta persona."
        : "El dispositivo no existe en tu organización.";

    private async Task<ActionResult<List<SolicitudObjetoDto>>> SolicitudesObjetoAsync(string tipo, int idObjeto, int? idPersona, CancellationToken ct)
    {
        if (await PersonaDelObjetoAsync(tipo, idObjeto, idPersona, ct) is not int persona) return NoEncontrado(NoExiste(tipo));
        var alcance = await SedesAlcanceAsync(ct);
        var ids = await Db.AutorizacionesObjeto.AsNoTracking()
            .Where(o => o.TipoObjeto == tipo && o.IdPersona == persona && (tipo == Vehiculo ? o.IdVehiculo == idObjeto : o.IdDispositivo == idObjeto)
                && (alcance == null || alcance.Contains(o.IdSede)))
            .OrderByDescending(o => o.IdAutorizacionObjeto).Select(o => o.IdAutorizacionObjeto).ToListAsync(ct);
        return Ok(await ProyectarSolicitudesAsync(ids, ct));
    }

    private async Task<ActionResult<List<RegistroDisponibleDto>>> RegistrosDisponiblesAsync(string tipo, int idObjeto, int? idPersona, CancellationToken ct)
    {
        if (await PersonaDelObjetoAsync(tipo, idObjeto, idPersona, ct) is not int persona) return NoEncontrado(NoExiste(tipo));
        var alcance = await SedesAlcanceAsync(ct);
        var candidatos = await (
            from a in Db.Autorizaciones.AsNoTracking()
            join s in Db.Sedes on a.IdSede equals s.IdSede
            join ar in Db.Areas on a.IdArea equals ar.IdArea
            let c = Db.CategoriasAcceso.FirstOrDefault(x => x.IdCategoriaAcceso == a.IdCategoriaAcceso)
            where a.IdPersona == persona && (a.Estado == Pendiente || a.Estado == Aprobada) && (alcance == null || alcance.Contains(a.IdSede))
                && (a.CupoIngresos == null || a.IngresosConsumidos < a.CupoIngresos)
                && (c == null || (tipo == Vehiculo ? c.PermiteVehiculos : c.PermiteDispositivos))
                && !Db.AutorizacionesObjeto.Any(o => o.IdAutorizacion == a.IdAutorizacion && o.TipoObjeto == tipo
                    && (tipo == Vehiculo ? o.IdVehiculo == idObjeto : o.IdDispositivo == idObjeto) && (o.Estado == Pendiente || o.Estado == Aprobada))
            orderby a.CreadoEn descending
            select new
            {
                Registro = a, s.ZonaHoraria,
                Dto = new RegistroDisponibleDto
                {
                    IdAutorizacion = a.IdAutorizacion, Estado = a.Estado, Categoria = c == null ? null : c.Nombre, Modalidad = a.Modalidad, Sede = s.Nombre, Area = ar.Nombre,
                    FechaInicio = a.FechaInicio, FechaFin = a.FechaFin,
                    Encargado = (from m in Db.MembresiasOrganizacion join u in Db.Usuarios on m.IdUsuario equals u.IdUsuario
                                 where m.IdMembresia == a.IdMembresiaResponsable select u.Correo).FirstOrDefault(),
                },
            }).ToListAsync(ct);
        var ahora = DateTime.UtcNow;
        return Ok(candidatos.Where(x => !ReglasAutorizacion.Vencio(x.Registro, ReglasAutorizacion.HoraLocal(ahora, x.ZonaHoraria))).Select(x => x.Dto).ToList());
    }

    private async Task<ActionResult<SolicitudObjetoDto>> SolicitarDesdeModuloAsync(string tipo, int idObjeto, int? idPersona, SolicitudObjetoEntrada request, CancellationToken ct)
    {
        if (await PersonaDelObjetoAsync(tipo, idObjeto, idPersona, ct) is not int persona) return NoEncontrado(NoExiste(tipo));
        var personaRegistro = await Db.Autorizaciones.AsNoTracking().Where(x => x.IdAutorizacion == request.IdAutorizacion).Select(x => (int?)x.IdPersona).SingleOrDefaultAsync(ct);
        if (personaRegistro is not null && personaRegistro != persona)
            return Invalido("El registro de acceso elegido es de otra persona: la solicitud debe ir en un registro de la persona asociada.");
        var (objeto, error) = await SolicitarObjetoAsync(request.IdAutorizacion, tipo, idObjeto, request.Motivo, null, ct);
        if (error is not null) return error;
        return Created($"/api/{(tipo == Vehiculo ? "vehiculos" : "dispositivos")}/solicitudes/{objeto!.IdAutorizacionObjeto}",
            (await ProyectarSolicitudesAsync([objeto.IdAutorizacionObjeto], ct)).Single());
    }

    private async Task<ActionResult<SolicitudObjetoDto>> DecidirDesdeModuloAsync(string tipo, int idSolicitud, string accion, string? motivo, CancellationToken ct)
    {
        var objeto = await Db.AutorizacionesObjeto.SingleOrDefaultAsync(x => x.IdAutorizacionObjeto == idSolicitud && x.TipoObjeto == tipo, ct);
        if (objeto is null || !EnAlcance(await SedesAlcanceAsync(ct), objeto.IdSede)) return NoEncontrado("La solicitud no existe o no está en tu alcance.");
        if (await DecidirObjetoAsync(objeto, accion, motivo, ct) is { } error) return error;
        return Ok((await ProyectarSolicitudesAsync([idSolicitud], ct)).Single());
    }

    private async Task<ActionResult<SolicitudObjetoDto>> ReenviarDesdeModuloAsync(string tipo, int idSolicitud, ReenvioObjetoEntrada request, CancellationToken ct)
    {
        var anterior = await Db.AutorizacionesObjeto.AsNoTracking().SingleOrDefaultAsync(x => x.IdAutorizacionObjeto == idSolicitud && x.TipoObjeto == tipo, ct);
        if (anterior is null || !EnAlcance(await SedesAlcanceAsync(ct), anterior.IdSede)) return NoEncontrado("La solicitud no existe o no está en tu alcance.");
        if (anterior.Estado != Revocada)
            return Conflicto($"Solo se reenvían solicitudes revocadas; esta está {TextoEstadoObjeto(anterior.Estado)}.{(anterior.Estado == Rechazada ? " Para una rechazada, usa «Solicitar acceso»." : "")}");
        if ((request.IdAutorizacion ?? anterior.IdAutorizacion) is not int idRegistro) return Invalido("Seleccione el registro de acceso para la nueva solicitud.");
        var personaRegistro = await Db.Autorizaciones.AsNoTracking().Where(x => x.IdAutorizacion == idRegistro).Select(x => (int?)x.IdPersona).SingleOrDefaultAsync(ct);
        if (personaRegistro is not null && personaRegistro != anterior.IdPersona)
            return Invalido("El registro de acceso elegido es de otra persona: el reenvío debe ir en un registro de la misma persona.");
        var (objeto, error) = await SolicitarObjetoAsync(idRegistro, tipo, anterior.IdVehiculo ?? anterior.IdDispositivo!.Value, request.Motivo, anterior, ct);
        if (error is not null) return error;
        return Created($"/api/{(tipo == Vehiculo ? "vehiculos" : "dispositivos")}/solicitudes/{objeto!.IdAutorizacionObjeto}",
            (await ProyectarSolicitudesAsync([objeto.IdAutorizacionObjeto], ct)).Single());
    }

    /// <summary>Solicitudes indicadas (en ese orden) con registro, encargado, actores, reenvíos y transiciones.</summary>
    private async Task<List<SolicitudObjetoDto>> ProyectarSolicitudesAsync(List<int> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        var filas = await (
            from o in Db.AutorizacionesObjeto.AsNoTracking()
            join p in Db.Personas on o.IdPersona equals p.IdPersona
            join s in Db.Sedes on o.IdSede equals s.IdSede
            where ids.Contains(o.IdAutorizacionObjeto)
            select new
            {
                o.IdAutorizacionObjeto, s.ZonaHoraria, o.FechaFin,
                Dto = new SolicitudObjetoDto
                {
                    IdAutorizacionObjeto = o.IdAutorizacionObjeto, TipoObjeto = o.TipoObjeto, IdObjeto = o.IdVehiculo ?? o.IdDispositivo ?? 0,
                    IdPersona = p.IdPersona, Persona = p.Nombres + " " + p.Apellidos, DocumentoPersona = p.NumeroDocumento, Estado = o.Estado,
                    IdAutorizacion = o.IdAutorizacion, Sede = s.Nombre, FechaInicio = o.FechaInicio, Motivo = o.Motivo, MotivoDecision = o.MotivoDecision,
                    SolicitadoEn = o.SolicitadoEn, DecididoEn = o.DecididoEn, IdAutorizacionObjetoAnterior = o.IdAutorizacionObjetoAnterior,
                    Area = Db.Areas.Where(a => a.IdArea == o.IdArea).Select(a => a.Nombre).FirstOrDefault(),
                    EstadoRegistro = Db.Autorizaciones.Where(a => a.IdAutorizacion == o.IdAutorizacion).Select(a => a.Estado).FirstOrDefault(),
                    Categoria = (from a in Db.Autorizaciones from c in Db.CategoriasAcceso
                                 where a.IdAutorizacion == o.IdAutorizacion && c.IdCategoriaAcceso == a.IdCategoriaAcceso select c.Nombre).FirstOrDefault(),
                    Encargado = (from a in Db.Autorizaciones join m in Db.MembresiasOrganizacion on a.IdMembresiaResponsable equals m.IdMembresia
                                 join u in Db.Usuarios on m.IdUsuario equals u.IdUsuario where a.IdAutorizacion == o.IdAutorizacion select u.Correo).FirstOrDefault(),
                    SolicitadoPor = Db.Usuarios.Where(u => u.IdUsuario == o.IdUsuarioSolicita).Select(u => u.Correo).FirstOrDefault(),
                    DecididoPor = Db.Usuarios.Where(u => u.IdUsuario == o.IdUsuarioDecide).Select(u => u.Correo).FirstOrDefault(),
                    ReenviadaComo = Db.AutorizacionesObjeto.Where(r => r.IdAutorizacionObjetoAnterior == o.IdAutorizacionObjeto).Select(r => (int?)r.IdAutorizacionObjeto).FirstOrDefault(),
                },
            }).ToListAsync(ct);
        var descripciones = await DescribirObjetosAsync(ids, ct);
        var transiciones = (await (
            from t in Db.AutorizacionesObjetoTransiciones.AsNoTracking()
            where ids.Contains(t.IdAutorizacionObjeto)
            orderby t.OcurridoEn, t.IdTransicion
            select new
            {
                t.IdAutorizacionObjeto,
                Dto = new TransicionObjetoDto
                {
                    EstadoAnterior = t.EstadoAnterior, EstadoNuevo = t.EstadoNuevo, Motivo = t.Motivo, OcurridoEn = t.OcurridoEn,
                    Actor = Db.Usuarios.Where(u => u.IdUsuario == t.IdUsuarioActor).Select(u => u.Correo).FirstOrDefault(),
                },
            }).ToListAsync(ct)).ToLookup(x => x.IdAutorizacionObjeto, x => x.Dto);

        var ahora = DateTime.UtcNow;
        var porId = filas.ToDictionary(x => x.IdAutorizacionObjeto);
        return ids.Where(porId.ContainsKey).Select(id =>
        {
            var fila = porId[id];
            var dto = fila.Dto;
            dto.Objeto = descripciones.GetValueOrDefault(id);
            dto.FechaFin = fila.FechaFin == SinFin ? null : fila.FechaFin;
            dto.Vencida = dto.Estado == Aprobada && fila.FechaFin < DateOnly.FromDateTime(ReglasAutorizacion.HoraLocal(ahora, fila.ZonaHoraria));
            dto.Transiciones = transiciones[id].ToList();
            return dto;
        }).ToList();
    }
}
