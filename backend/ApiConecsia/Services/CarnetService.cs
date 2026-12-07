using ConecsIA.Application.DTOs;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using static ApiConecsia.Services.ReglasAcceso;

namespace ApiConecsia.Services;

/// <summary>
/// Evalúa un token QR y arma el carnet digital. Una sola regla para la vista pública y la validación operativa: firma válida,
/// hash activo en <c>token_qr</c> de esa misma organización, registro Aprobado y vigencia/horario en la hora local de la sede
/// (el mismo cálculo que decide la entrada). Lee sin filtro de organización (no hay sesión en la vista pública) pero siempre
/// acotado por la organización firmada en el token. Los datos personales solo se devuelven con el token activo y el acceso aprobado.
/// </summary>
public sealed class CarnetService(ConecsiaDbContext db, TokenQrFirmado firmador, MarcaService marcas)
{
    public const string Vencido = "Vencido", AunNoInicia = "AunNoInicia", FueraDeHorario = "FueraDeHorario", Revocado = "Revocado",
        TokenInvalido = "TokenInvalido", Agotado = "Agotado", InvitacionNoConfirmada = "InvitacionNoConfirmada";

    public sealed record Resultado(CarnetDto Carnet, int? IdOrganizacion, int? IdAutorizacion, int? IdSede, int? IdPersona, MarcaResuelta Marca);

    private static readonly string[] Dias = ["", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo"];

    public static string TextoMotivo(string motivo) => motivo switch
    {
        Vencido => "El acceso ya venció.",
        AunNoInicia => "El acceso aún no inicia.",
        FueraDeHorario => "Fuera del horario permitido.",
        Revocado => "El acceso fue revocado, cancelado o reemplazado por uno nuevo.",
        Agotado => "El acceso ya fue utilizado.",
        InvitacionNoConfirmada => "La invitación de la visita no está aceptada.",
        _ => "El código no es válido.",
    };

    /// <summary>Documento enmascarado: solo los últimos 4 caracteres (p. ej. ****5678).</summary>
    public static string EnmascararDocumento(string documento)
    {
        var limpio = documento.Trim();
        return limpio.Length <= 4 ? "****" : "****" + limpio[^4..];
    }

    private static Resultado Inactivo(string motivo, MarcaResuelta marca, int? idOrganizacion = null, int? idAutorizacion = null, int? idSede = null, int? idPersona = null) =>
        new(new CarnetDto
        {
            Estado = "INACTIVO", Motivo = motivo, MotivoTexto = TextoMotivo(motivo), ConsultadoEn = DateTime.UtcNow, Marca = ProyectarMarca(marca),
        }, idOrganizacion, idAutorizacion, idSede, idPersona, marca);

    public static MarcaPublicaDto ProyectarMarca(MarcaResuelta m) => new()
    {
        NombreComercial = m.Nombre, ColorPrimario = m.ColorPrimario, ColorSecundario = m.ColorSecundario, TieneLogo = m.IdArchivoLogo is not null, PiePagina = m.PiePagina,
    };

    /// <summary>Verifica la firma y que el token siga activo. Devuelve la credencial o null (sin distinguir la causa hacia fuera).</summary>
    public async Task<(TokenQrFirmado.Carga? Carga, TokenQr? Credencial)> BuscarCredencialAsync(string? token, CancellationToken ct)
    {
        var carga = firmador.Verificar(token);
        if (carga is null) return (null, null);
        var hash = TokenQrFirmado.Hash(token!);
        var credencial = await db.TokensQr.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x =>
            x.HashSha256 == hash && x.IdOrganizacion == carga.IdOrganizacion && x.IdAutorizacion == carga.IdAutorizacion && x.Jti == carga.Jti, ct);
        return (carga, credencial);
    }

    public async Task<Resultado> EvaluarAsync(string? token, CancellationToken ct)
    {
        var (carga, credencial) = await BuscarCredencialAsync(token, ct);
        if (carga is null || credencial is null) return Inactivo(TokenInvalido, MarcaResuelta.ConecsIA);
        var org = carga.IdOrganizacion;
        var a = await db.Autorizaciones.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.IdOrganizacion == org && x.IdAutorizacion == carga.IdAutorizacion, ct);
        // Marca de la sede del acceso (su personalización sobre la general de la organización).
        var marca = await marcas.ResolverAsync(org, a?.IdSede, ct);
        if (credencial.Estado != "Activo") return Inactivo(Revocado, marca, org, carga.IdAutorizacion);
        if (a is null || !await db.Organizaciones.AnyAsync(x => x.IdOrganizacion == org && x.Estado == "Activa", ct))
            return Inactivo(TokenInvalido, MarcaResuelta.ConecsIA);
        if (a.Estado is Revocada or Cancelada) return Inactivo(Revocado, marca, org, a.IdAutorizacion, a.IdSede, a.IdPersona);
        if (a.Estado != Aprobada) return Inactivo(TokenInvalido, MarcaResuelta.ConecsIA);
        // RF-12: el QR identifica solo invitaciones aceptadas (o con ingreso) y vigentes; la vigencia del acceso se evalúa después.
        var invitacion = await db.InvitacionesAcceso.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && x.IdAutorizacion == a.IdAutorizacion)
            .Select(x => x.Estado).SingleOrDefaultAsync(ct);
        if (invitacion is not null && !ReglasInvitacion.HabilitaIngreso(invitacion)) return Inactivo(InvitacionNoConfirmada, marca, org, a.IdAutorizacion, a.IdSede, a.IdPersona);
        return await ConstruirAsync(a, marca, ct);
    }

    /// <summary>
    /// Arma el carnet de un registro con su vigencia actual (no evalúa el estado del token). La usan la vista pública, la
    /// validación operativa y el correo, para que los tres muestren lo mismo.
    /// </summary>
    public async Task<Resultado> ConstruirAsync(Autorizacion a, MarcaResuelta marca, CancellationToken ct)
    {
        var org = a.IdOrganizacion;
        var persona = await db.Personas.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.IdOrganizacion == org && x.IdPersona == a.IdPersona, ct);
        if (persona is null || !persona.Activo) return Inactivo(Revocado, marca, org, a.IdAutorizacion, a.IdSede, a.IdPersona);
        var sede = await db.Sedes.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.IdOrganizacion == org && x.IdSede == a.IdSede, ct);
        var area = await db.Areas.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.IdOrganizacion == org && x.IdArea == a.IdArea, ct);
        var tipo = await db.TiposPersona.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && x.IdTipoPersona == persona.IdTipoPersona).Select(x => x.Nombre).SingleOrDefaultAsync(ct);

        var ahora = DateTime.UtcNow;
        var local = ReglasAutorizacion.HoraLocal(ahora, sede.ZonaHoraria);
        var horario = HorarioEfectivo(a,
            (await db.AutorizacionesHorarios.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && x.IdAutorizacion == a.IdAutorizacion).ToListAsync(ct))
                .Select(x => new Franja(x.DiaSemana, x.HoraInicio, x.HoraFin)),
            await db.HorariosBase.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && (x.IdSede == null || x.IdSede == a.IdSede)).ToListAsync(ct));
        var vigencia = Vigencia(a, horario, local);
        var motivo = vigencia switch
        {
            "Vigente" => null,
            "Programada" => AunNoInicia,
            "FueraDeHorario" => FueraDeHorario,
            "Vencida" => Vencido,
            "Consumida" => Agotado,
            _ => TokenInvalido,
        };

        var carnet = new CarnetDto
        {
            Estado = motivo is null ? "ACTIVO" : "INACTIVO", Motivo = motivo, MotivoTexto = motivo is null ? null : TextoMotivo(motivo),
            ConsultadoEn = ahora, ZonaHoraria = sede.ZonaHoraria, ConsultadoLocal = local.ToString("yyyy-MM-dd HH:mm:ss"),
            Marca = ProyectarMarca(marca), Nombre = $"{persona.Nombres} {persona.Apellidos}".Trim(), TipoPersona = tipo,
            DocumentoEnmascarado = EnmascararDocumento(persona.NumeroDocumento), Organizacion = marca.Nombre, Sede = sede.Nombre,
            EtiquetaDestino = marca.EtiquetaDestino, Destino = area.Nombre, Autorizador = await NombreAutorizadorAsync(a, ct),
            TieneFoto = persona.IdArchivoFoto is not null,
            Vigencia = new VigenciaCarnetDto
            {
                Modalidad = ReglasAutorizacion.TextoModalidad(a.Modalidad), Desde = a.FechaInicio, Hasta = a.FechaFin,
                HoraInicio = a.HoraInicio?.ToString("HH\\:mm"), HoraFin = a.HoraFin?.ToString("HH\\:mm"),
                Franjas = horario.OrderBy(f => f.DiaSemana).ThenBy(f => f.HoraInicio)
                    .Select(f => new FranjaCarnetDto { DiaSemana = f.DiaSemana, Dia = Dias[f.DiaSemana], HoraInicio = f.HoraInicio.ToString("HH\\:mm"), HoraFin = f.HoraFin.ToString("HH\\:mm") }).ToList(),
            },
        };
        return new Resultado(carnet, org, a.IdAutorizacion, a.IdSede, a.IdPersona, marca);
    }

    /// <summary>Quien decidió el acceso (su persona de la membresía) o, si fue automático, el anfitrión.</summary>
    private async Task<string?> NombreAutorizadorAsync(Autorizacion a, CancellationToken ct)
    {
        var org = a.IdOrganizacion;
        int? idPersona = null;
        if (a.IdUsuarioDecide is int decide)
            idPersona = await db.MembresiasOrganizacion.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.IdOrganizacion == org && x.IdUsuario == decide).Select(x => x.IdPersona).FirstOrDefaultAsync(ct);
        idPersona ??= await db.MembresiasOrganizacion.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IdOrganizacion == org && x.IdMembresia == a.IdMembresiaResponsable).Select(x => x.IdPersona).FirstOrDefaultAsync(ct);
        if (idPersona is not int id) return null;
        var p = await db.Personas.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && x.IdPersona == id)
            .Select(x => new { x.Nombres, x.Apellidos }).SingleOrDefaultAsync(ct);
        return p is null ? null : $"{p.Nombres} {p.Apellidos}".Trim();
    }
}
