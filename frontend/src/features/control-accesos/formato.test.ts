import { describe, expect, it } from 'vitest'
import { condicionesCortas, rangoFechas, resumenFranjas } from './formato'

const base = { fechaFin: null, horaInicio: null, horaFin: null, horario: [], usaHorarioBase: false }
const franja = (d: number, i = '07:00:00', f = '17:00:00') => ({ diaSemana: d, horaInicio: i, horaFin: f })

describe('formato compacto de condiciones', () => {
  it('resume rangos de fechas', () => {
    expect(rangoFechas('2026-12-01', '2026-12-31')).toBe('01 dic – 31 dic 2026')
    expect(rangoFechas('2026-10-27', '2026-10-27')).toBe('27 oct 2026')
    expect(rangoFechas('2026-12-01', '2027-01-15')).toBe('01 dic 2026 – 15 ene 2027')
    expect(rangoFechas('2026-12-01', null)).toBe('Desde 01 dic 2026')
  })

  it('agrupa días consecutivos con el mismo horario', () => {
    expect(resumenFranjas([1, 2, 3, 4, 5].map((d) => franja(d)))).toBe('Lun – Vie, 07:00 – 17:00')
    expect(resumenFranjas([franja(1), franja(3)])).toBe('Lun, Mié, 07:00 – 17:00')
    expect(resumenFranjas([franja(1), franja(6, '08:00:00', '12:00:00')])).toBe('Lun, 07:00 – 17:00 +1')
  })

  it('da fechas y horario según el tipo de permanencia', () => {
    expect(condicionesCortas({ ...base, modalidad: 'Unica', fechaInicio: '2026-10-27', horaInicio: '14:20:00', horaFin: '19:20:00' }))
      .toMatchObject({ fechas: '27 oct 2026', horario: '14:20 – 19:20' })
    expect(condicionesCortas({ ...base, modalidad: 'Recurrente', fechaInicio: '2026-12-01', fechaFin: '2026-12-31', horario: [1, 2, 3, 4, 5].map((d) => franja(d)) }))
      .toMatchObject({ fechas: '01 dic – 31 dic 2026', horario: 'Lun – Vie, 07:00 – 17:00' })
    expect(condicionesCortas({ ...base, modalidad: 'Permanente', fechaInicio: '2026-12-01' }).horario).toBe('Cualquier hora')
  })
})
