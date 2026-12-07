using ApiConecsia.Helpers;
using ApiConecsia.Services;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Seguridad;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static ApiConecsia.Services.ReglasAcceso;

namespace ApiConecsia.Controllers;

/// <summary>
/// «Gestionar acceso» desde Personas: dice si la persona ya tiene un registro de acceso activo para abrirlo en lugar de crear
/// otro. Solo lectura; la creación sigue validando en servidor que no exista un registro que se cruce (misma sede y destino).
/// </summary>
public sealed partial class AccesosController
{
    /// <summary>
    /// Registro de acceso activo de la persona dentro del alcance del usuario. Activo = Pendiente o Aprobado, sin vencer y con
    /// cupo, o con una permanencia abierta (la persona está dentro). Si hay varios, el primero es el de la persona dentro, luego
    /// el aprobado y luego el más reciente.
    /// </summary>
    /// <response code="200">Resultado (IdAutorizacion null si no tiene registro activo).</response>
    /// <response code="404">La persona no existe en la organización activa.</response>
    [HttpGet("persona/{idPersona:int}")]
    [RequiereModulo(CodigosModulo.ControlAccesos, AccionModulo.Consultar)]
    [ProducesResponseType(typeof(AccesoPersonaDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AccesoPersonaDto>> AccesoDePersona(int idPersona, CancellationToken ct)
    {
        var persona = await Db.Personas.AsNoTracking().Where(x => x.IdPersona == idPersona)
            .Select(x => new { x.IdPersona, x.Nombres, x.Apellidos, x.NumeroDocumento, x.Activo }).SingleOrDefaultAsync(ct);
        if (persona is null) return NoEncontrado("La persona no existe en tu organización.");

        var propios = (await EnAlcanceAsync(ct)).Where(x => x.IdPersona == idPersona);
        var total = await propios.CountAsync(ct);
        var candidatos = await propios.Where(x => x.Estado == Pendiente || x.Estado == Aprobada).ToListAsync(ct);
        var ids = candidatos.Select(x => x.IdAutorizacion).ToList();
        var dentro = (await (from pe in Db.Permanencias.AsNoTracking() join v in Db.Visitas on pe.IdVisita equals v.IdVisita
                             where pe.Estado == "Abierta" && v.IdAutorizacion != null && ids.Contains(v.IdAutorizacion!.Value)
                             select v.IdAutorizacion!.Value).ToListAsync(ct)).ToHashSet();
        var idsSede = candidatos.Select(x => x.IdSede).Distinct().ToList();
        var zonas = await Db.Sedes.AsNoTracking().Where(x => idsSede.Contains(x.IdSede)).ToDictionaryAsync(x => x.IdSede, x => x.ZonaHoraria, ct);

        var ahora = DateTime.UtcNow;
        var activos = candidatos
            .Where(a => dentro.Contains(a.IdAutorizacion) || (!ReglasAutorizacion.Vencio(a, ReglasAutorizacion.HoraLocal(ahora, zonas[a.IdSede]))
                && (ReglasVisita.CupoEfectivo(a) is not int cupo || a.IngresosConsumidos < cupo)))
            .OrderByDescending(a => dentro.Contains(a.IdAutorizacion))
            .ThenByDescending(a => a.Estado == Aprobada)
            .ThenByDescending(a => a.CreadoEn).ThenByDescending(a => a.IdAutorizacion)
            .Select(a => a.IdAutorizacion).ToList();

        return Ok(new AccesoPersonaDto
        {
            IdPersona = persona.IdPersona, Persona = $"{persona.Nombres} {persona.Apellidos}".Trim(), DocumentoPersona = persona.NumeroDocumento,
            PersonaActiva = persona.Activo, IdAutorizacion = activos.Count > 0 ? activos[0] : null, Activos = activos, Total = total,
        });
    }
}
