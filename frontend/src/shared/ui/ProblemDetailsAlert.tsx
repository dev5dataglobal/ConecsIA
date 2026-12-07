import { esClaveTexto, useT } from '../i18n/traductor'
import type { ProblemDetails } from '../api/problemDetails'

/** Presenta los errores de la API con mensajes comprensibles para la persona usuaria. */
export function ProblemDetailsAlert({ problem }: { problem: ProblemDetails }) {
  const t = useT()
  const esErrorServidor = problem.status === undefined || problem.status >= 500
  const titulo =
    problem.title && esClaveTexto(problem.title)
      ? t(problem.title)
      : (problem.title ?? t('error.titulo'))
  const tieneCampos = problem.errors && Object.keys(problem.errors).length > 0
  const mensajeEstado =
    problem.status === 403
      ? 'No tienes permisos para realizar esta acción.'
      : undefined
  const mostrarReferencia = Boolean(problem.traceId) && esErrorServidor

  return (
    <div
      role="alert"
      className="rounded-[var(--ui-radio-sm)] border border-[var(--ui-rojo-tenue)] bg-[var(--ui-rojo-tenue)] px-4 py-3 text-sm leading-normal text-[var(--ui-rojo-texto)]"
    >
      <p className="font-medium">
        {esErrorServidor && problem.status !== 0 ? t('error.titulo') : titulo}
      </p>
      {!esErrorServidor && problem.detail && <p className="mt-1">{problem.detail}</p>}
      {mensajeEstado && <p className="mt-1">{mensajeEstado}</p>}
      {tieneCampos && <p className="mt-1">{t('error.revisarCampos')}</p>}
      {problem.status === 0 && <p className="mt-1">{t('error.sinConexion')}</p>}
      {mostrarReferencia && (
        <p className="ui-sello mt-2">
          {t('error.referencia', { traceId: problem.traceId ?? '' })}
        </p>
      )}
    </div>
  )
}
