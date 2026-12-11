import { useQuery } from '@tanstack/react-query'
import { useState, type CSSProperties } from 'react'
import { Link } from 'react-router'
import { useShell } from '../../app/shell/contextoShell'
import { Icono, type NombreIcono } from '../../shared/ui/Icono'
import { MascotaConecsia } from '../../shared/ui/Marca'
import { Selector } from '../../shared/ui/Selector'
import { useMisModulos } from '../modulos/apiModulos'
import { consultarDashboard, type PeriodoDashboard } from './apiDashboard'
import './dashboard.css'

const formatoHora = new Intl.DateTimeFormat('es-CO', { hour: '2-digit', minute: '2-digit' })
const formatoDia = new Intl.DateTimeFormat('es-CO', { weekday: 'short' })
const formatoVence = new Intl.DateTimeFormat('es-CO', { weekday: 'short', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' })
const formatoFecha = new Intl.DateTimeFormat('es-CO', { weekday: 'long', day: 'numeric', month: 'long' })

/** Fecha local AAAA-MM-DD, para resaltar el día actual en la gráfica principal. */
function claveDia(fecha: Date) {
  const mes = String(fecha.getMonth() + 1).padStart(2, '0')
  const dia = String(fecha.getDate()).padStart(2, '0')
  return `${fecha.getFullYear()}-${mes}-${dia}`
}

export function DashboardPage() {
  const { abrirPerfil } = useShell()
  const [periodo, setPeriodo] = useState<PeriodoDashboard>('7d')
  const [sedeId, setSedeId] = useState<number | undefined>()
  const [hoy] = useState(() => new Date())
  const dashboard = useQuery({
    queryKey: ['dashboard', periodo, sedeId],
    queryFn: () => consultarDashboard(periodo, sedeId),
  })
  // La lista de sedes se toma de la consulta sin filtro para que el selector no se reduzca a la sede elegida.
  const sedes = useQuery({ queryKey: ['dashboard', periodo, undefined], queryFn: () => consultarDashboard(periodo), enabled: sedeId !== undefined })
  const datos = dashboard.data
  const listaSedes = (sedeId === undefined ? datos?.sedes : sedes.data?.sedes) ?? datos?.sedes ?? []
  const modulos = useMisModulos()
  const puedeAdministrar = modulos.data?.some((m) => m.codigo === 'administracion') ?? false
  const textoPeriodo = periodo === 'hoy' ? 'hoy' : 'los últimos 7 días'
  const hoyClave = claveDia(hoy)

  const maxVisitas = Math.max(...(datos?.visitasPorDia.map((item) => item.total) ?? [0]), 1)
  const totalDistribucion = datos?.distribucionPorTipo.reduce((total, item) => total + item.total, 0) ?? 0
  const franjas = datos?.entradasPorHora ?? []
  const totalFranjas = franjas.reduce((total, f) => total + f.total, 0)
  const maxFranja = Math.max(...franjas.map((f) => f.total), 1)
  const horaPico = totalFranjas > 0 ? franjas.reduce((a, b) => (b.total > a.total ? b : a)) : undefined
  const maxTipo = Math.max(...(datos?.distribucionPorTipo.map((item) => item.total) ?? [0]), 1)

  return (
    <div className="db">
      <header className="db-cabecera">
        <MascotaConecsia className="db-mascota" />
        <div className="db-cabecera-texto">
          <nav className="db-migas" aria-label="Ruta de navegación">
            Inicio <span aria-hidden="true">/</span> Dashboard
          </nav>
          <h1 id="db-titulo">Inicio</h1>
          <p className="db-contexto">
            {datos && (
              <>
                <span>{datos.organizacion.nombre}</span>
                <span aria-hidden="true">·</span>
              </>
            )}
            <span>{sedeId ? (listaSedes.find((sede) => sede.idSede === sedeId)?.nombre ?? 'Sede') : 'Todas las sedes'}</span>
            <span aria-hidden="true">·</span>
            <span>{formatoFecha.format(hoy)}</span>
            {dashboard.dataUpdatedAt > 0 && (
              <span className="ui-sello db-actualizado">Actualizado {formatoHora.format(dashboard.dataUpdatedAt)}</span>
            )}
          </p>
        </div>

        <div className="db-controles">
          <Selector
            className="db-sede"
            etiqueta="Sede"
            icono={<Icono nombre="sede" />}
            valor={String(sedeId ?? '')}
            onChange={(v) => setSedeId(v ? Number(v) : undefined)}
            opciones={[{ valor: '', texto: 'Todas las sedes' }, ...listaSedes.map((sede) => ({ valor: String(sede.idSede), texto: sede.nombre }))]}
          />
          <div className="db-segmento" role="radiogroup" aria-label="Periodo">
            {(['hoy', '7d'] as const).map((valor) => (
              <button
                key={valor}
                type="button"
                role="radio"
                aria-checked={periodo === valor}
                onClick={() => setPeriodo(valor)}
              >
                {valor === 'hoy' ? 'Hoy' : '7 días'}
              </button>
            ))}
          </div>
          <div className="db-acciones" aria-label="Accesos rápidos">
            <button type="button" className="db-accion" onClick={() => void dashboard.refetch()} disabled={dashboard.isFetching}>
              <Icono nombre="actualizar" className={dashboard.isFetching ? 'db-girando' : undefined} />
              {dashboard.isFetching ? 'Actualizando…' : 'Actualizar'}
            </button>
            {puedeAdministrar && (
              <Link to="/administracion" className="db-accion">
                <Icono nombre="administracion" /> Administración
              </Link>
            )}
            <button type="button" className="db-accion" onClick={abrirPerfil}>
              <Icono nombre="perfil" /> Mi perfil
            </button>
          </div>
        </div>
      </header>

      {dashboard.isLoading && <Esqueleto />}

      {dashboard.isError && (
        <section className="db-tarjeta db-estado-error" role="alert">
          <Icono nombre="alertas" className="db-estado-icono" />
          <h2>No se pudo cargar el dashboard</h2>
          <p>Verifica tu sesión o inténtalo de nuevo.</p>
          <button type="button" className="db-boton" onClick={() => void dashboard.refetch()}>
            Reintentar
          </button>
        </section>
      )}

      {datos && (
        <div className="db-contenido">
          <section className="db-metricas" aria-label="Indicadores principales">
            <Metrica
              etiqueta="Personas actualmente dentro"
              valor={datos.resumen.personasDentro}
              nota="Permanencias abiertas"
              icono="personas"
              estado="dentro"
            />
            <Metrica
              etiqueta="Visitas registradas"
              valor={datos.resumen.visitas}
              nota={periodo === 'hoy' ? 'Durante hoy' : 'Últimos 7 días'}
              icono="visitas"
            />
            <Metrica
              etiqueta="Autorizaciones activas"
              valor={datos.resumen.autorizacionesActivas}
              nota="Con vigencia actual"
              icono="autorizaciones"
            />
            <Metrica
              etiqueta="Alertas pendientes"
              valor={datos.resumen.alertasPendientes}
              nota={datos.resumen.alertasPendientes ? 'Requieren revisión' : 'Sin pendientes'}
              icono="alertas"
              estado={datos.resumen.alertasPendientes ? 'alerta' : undefined}
            />
          </section>

          <section className="db-metricas" aria-label="Autorizaciones y seguimiento">
            <Metrica
              etiqueta="Autorizaciones pendientes"
              valor={datos.resumen.autorizacionesPendientes}
              nota="Esperan una decisión"
              icono="autorizaciones"
              estado={datos.resumen.autorizacionesPendientes ? 'atencion' : undefined}
            />
            <Metrica
              etiqueta="Autorizaciones rechazadas"
              valor={datos.resumen.autorizacionesRechazadas}
              nota={periodo === 'hoy' ? 'Rechazadas hoy' : 'Rechazadas en 7 días'}
              icono="cerrar"
            />
            <Metrica
              etiqueta="Por vencer"
              valor={datos.resumen.autorizacionesPorVencer}
              nota={`Terminan en las próximas ${datos.ventanaPorVencerHoras} h`}
              icono="reloj"
              estado={datos.resumen.autorizacionesPorVencer ? 'atencion' : undefined}
            />
            <Metrica
              etiqueta="Sin salida registrada"
              valor={datos.resumen.personasSinSalida}
              nota={datos.resumen.personasSinSalida ? 'Pasó su horario autorizado' : 'Ninguna fuera de horario'}
              icono="salida"
              estado={datos.resumen.personasSinSalida ? 'alerta' : undefined}
            />
          </section>

          <section className="db-rejilla">
            <article className="db-tarjeta db-principal">
              <Encabezado titulo={`Visitas de ${textoPeriodo}`} subtitulo="Registros confirmados por día" />
              {datos.visitasPorDia.length === 0 ? (
                <Vacio texto="No hay visitas en este periodo" />
              ) : (
                <div className="db-barras" role="img" aria-label={`Visitas por día: ${datos.visitasPorDia.map((d) => `${d.fecha} ${d.total}`).join(', ')}`}>
                  {datos.visitasPorDia.map((item) => (
                    <div className="db-barra" key={item.fecha} data-actual={item.fecha === hoyClave || undefined}>
                      <span className="db-barra-valor">{item.total}</span>
                      <div className="db-barra-pista">
                        <i style={{ '--alto': `${Math.max((item.total / maxVisitas) * 100, 2)}%` } as CSSProperties} />
                      </div>
                      <small>{formatoDia.format(new Date(`${item.fecha}T12:00:00`)).replace('.', '')}</small>
                    </div>
                  ))}
                </div>
              )}
            </article>

            <article className="db-tarjeta">
              <Encabezado titulo="Ingresos por tipo de persona" subtitulo={`Entradas confirmadas de ${textoPeriodo}`} />
              {totalDistribucion === 0 ? (
                <Vacio texto="No hay ingresos registrados" />
              ) : (
                <>
                  <p className="db-total">
                    <strong>{totalDistribucion.toLocaleString('es-CO')}</strong> <span>ingresos</span>
                  </p>
                  <ul className="db-tipos">
                    {datos.distribucionPorTipo.map((item) => (
                      <li key={item.tipo}>
                        <span className="db-tipo-nombre">{item.tipo}</span>
                        <span className="ui-sello">{Math.round((item.total / totalDistribucion) * 100)}%</span>
                        <span className="db-tipo-pista" aria-hidden="true">
                          <i style={{ '--ancho': `${(item.total / maxTipo) * 100}%` } as CSSProperties} />
                        </span>
                      </li>
                    ))}
                  </ul>
                </>
              )}
            </article>

            <article className="db-tarjeta db-franjas-tarjeta">
              <Encabezado
                titulo="Entradas por franja horaria"
                subtitulo={horaPico ? `Hora local de cada sede · mayor afluencia ${String(horaPico.hora).padStart(2, '0')}:00` : 'Hora local de cada sede'}
              />
              {totalFranjas === 0 ? (
                <Vacio texto="No hay entradas en este periodo" />
              ) : (
                <div className="db-franjas" role="img" aria-label={`Entradas por hora: ${franjas.filter((f) => f.total > 0).map((f) => `${f.hora}:00 ${f.total}`).join(', ')}`}>
                  {franjas.map((franja) => (
                    <div className="db-franja" key={franja.hora} data-pico={franja === horaPico || undefined} title={`${String(franja.hora).padStart(2, '0')}:00 — ${franja.total}`}>
                      <div className="db-franja-pista">
                        <i style={{ '--alto': `${franja.total ? Math.max((franja.total / maxFranja) * 100, 4) : 0}%` } as CSSProperties} />
                      </div>
                      <small>{franja.hora % 3 === 0 ? String(franja.hora).padStart(2, '0') : ''}</small>
                    </div>
                  ))}
                </div>
              )}
            </article>

            <article className="db-tarjeta">
              <Encabezado
                titulo="Por vencer"
                subtitulo={`Autorizaciones que terminan en ${datos.ventanaPorVencerHoras} h`}
                insignia={datos.resumen.autorizacionesPorVencer}
              />
              {datos.porVencer.length === 0 ? (
                <Vacio texto="Ninguna autorización por vencer" />
              ) : (
                <ul className="db-lista">
                  {datos.porVencer.map((item) => (
                    <li key={item.idAutorizacion}>
                      <div>
                        <strong>{item.persona}</strong>
                        <span>{item.sede} · {item.modalidad}</span>
                      </div>
                      <time className="ui-sello" dateTime={item.venceLocal}>{formatoVence.format(new Date(item.venceLocal)).replace('.', '')}</time>
                    </li>
                  ))}
                </ul>
              )}
            </article>

            <article className="db-tarjeta">
              <Encabezado
                titulo="Sin salida registrada"
                subtitulo="Siguen dentro pasado su horario autorizado"
                insignia={datos.resumen.personasSinSalida}
              />
              {datos.sinSalida.length === 0 ? (
                <Vacio texto="Nadie fuera de horario" />
              ) : (
                <ul className="db-lista">
                  {datos.sinSalida.map((item) => (
                    <li key={item.idPermanencia}>
                      <div>
                        <strong>{item.persona}</strong>
                        <span>{item.sede}</span>
                      </div>
                      <time className="ui-sello" dateTime={item.entradaEn}>{formatoVence.format(new Date(item.entradaEn)).replace('.', '')}</time>
                    </li>
                  ))}
                </ul>
              )}
            </article>

            <article className="db-tarjeta db-dentro">
              <Encabezado
                titulo="Dentro ahora"
                subtitulo="Permanencias abiertas más recientes"
                insignia={datos.resumen.personasDentro}
              />
              {datos.personasDentro.length === 0 ? (
                <Vacio texto="No hay personas dentro en este momento" />
              ) : (
                <div className="db-tabla-wrap">
                  <table className="db-tabla">
                    <thead>
                      <tr>
                        <th scope="col">Persona</th>
                        <th scope="col">Tipo</th>
                        <th scope="col">Entrada</th>
                        <th scope="col">Zona / destino</th>
                        <th scope="col">Estado</th>
                      </tr>
                    </thead>
                    <tbody>
                      {datos.personasDentro.map((persona) => (
                        <tr key={persona.idPersona}>
                          <td>
                            <span className="db-persona">
                              <span className="db-avatar" aria-hidden="true">
                                {iniciales(persona.persona)}
                              </span>
                              <strong>{persona.persona}</strong>
                            </span>
                          </td>
                          <td>{persona.tipo}</td>
                          <td>
                            <time className="ui-sello" dateTime={persona.entradaEn}>{formatoHora.format(new Date(persona.entradaEn))}</time>
                          </td>
                          <td>{persona.zonaDestino ?? '—'}</td>
                          <td>
                            <span className="db-estado">
                              <i className="db-punto" aria-hidden="true" />
                              {persona.estado}
                            </span>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </article>

            <article className="db-tarjeta">
              <Encabezado titulo="Actividad reciente" subtitulo="Entradas, salidas y alertas del periodo" />
              {datos.actividadReciente.length === 0 ? (
                <Vacio texto="No hay actividad reciente" />
              ) : (
                <ol className="db-actividad">
                  {datos.actividadReciente.map((actividad, indice) => (
                    <li key={`${actividad.ocurrioEn}-${indice}`} data-tipo={actividad.tipo}>
                      <Icono
                        nombre={actividad.tipo === 'alerta' ? 'alertas' : actividad.tipo === 'salida' ? 'salida' : 'entrada'}
                        className="db-actividad-icono"
                      />
                      <div>
                        <strong>{actividad.titulo}</strong>
                        <span>{actividad.detalle ?? 'Sin detalle'}</span>
                      </div>
                      <time className="ui-sello" dateTime={actividad.ocurrioEn}>{formatoHora.format(new Date(actividad.ocurrioEn))}</time>
                    </li>
                  ))}
                </ol>
              )}
            </article>
          </section>
        </div>
      )}
    </div>
  )
}

function iniciales(nombre: string) {
  return nombre
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((parte) => parte.charAt(0).toUpperCase())
    .join('')
}

function Metrica({ etiqueta, valor, nota, icono, estado }: { etiqueta: string; valor: number; nota: string; icono: NombreIcono; estado?: 'dentro' | 'alerta' | 'atencion' }) {
  return (
    <article className="db-metrica" data-estado={estado}>
      <span className="db-metrica-tile" aria-hidden="true"><Icono nombre={icono} /></span>
      <span className="db-metrica-etiqueta">
        {estado === 'dentro' && <i className="db-punto" aria-hidden="true" />}
        {etiqueta}
      </span>
      <strong className="db-metrica-valor">{valor.toLocaleString('es-CO')}</strong>
      <small className="db-metrica-nota">{nota}</small>
    </article>
  )
}

function Encabezado({ titulo, subtitulo, insignia }: { titulo: string; subtitulo: string; insignia?: number }) {
  return (
    <header className="db-tarjeta-cab">
      <h2>{titulo}</h2>
      {insignia !== undefined && insignia > 0 && (
        <span className="db-conteo ui-sello">
          <i className="db-punto" aria-hidden="true" />
          {insignia}
        </span>
      )}
      <p>{subtitulo}</p>
    </header>
  )
}

function Vacio({ texto }: { texto: string }) {
  return (
    <div className="db-vacio">
      <Icono nombre="vacio" />
      <p>{texto}</p>
    </div>
  )
}

function Esqueleto() {
  return (
    <div className="db-esqueleto" aria-busy="true" aria-label="Cargando dashboard">
      <div /><div /><div /><div />
      <div className="db-esqueleto-ancho" /><div className="db-esqueleto-angosto" />
    </div>
  )
}
