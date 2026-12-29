import type { Dayjs } from 'dayjs'

export interface AboutMeta {
  repo: string
  valid: boolean
  tag: string
  sha: string
  buildTime: Dayjs
}
