import { Group } from '@mantine/core'
import { FC } from 'react'
import { LogoHeader } from '@Components/LogoHeader'
import { TeamActions } from './TeamActions'
import { TeamsContent } from './TeamsContent'
import { TeamsViewProps } from './types'

const DesktopTeams: FC<TeamsViewProps> = ({ onOpenJoin, onOpenCreate, ...contentProps }) => (
  <>
    <Group justify="space-between">
      <LogoHeader />
      <Group justify="right">
        <TeamActions onOpenJoin={onOpenJoin} onOpenCreate={onOpenCreate} />
      </Group>
    </Group>
    <TeamsContent {...contentProps} cols={2} spacing="xl" p="2rem" emptyMaxWidth="100%" />
  </>
)

export default DesktopTeams
