import { SimpleGridProps } from '@mantine/core'
import { TeamInfoModel } from '@Api'

export interface TeamsViewProps {
  teams?: TeamInfoModel[]
  ready: boolean
  userId?: string
  onEditTeam: (team: TeamInfoModel) => void
  onOpenJoin: () => void
  onOpenCreate: () => void
}

export interface TeamsContentProps
  extends
    Pick<TeamsViewProps, 'teams' | 'ready' | 'userId' | 'onEditTeam'>,
    Pick<SimpleGridProps, 'cols' | 'spacing' | 'p'> {
  emptyMaxWidth: string
}
