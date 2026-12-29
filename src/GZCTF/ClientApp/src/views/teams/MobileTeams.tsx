import { Group } from '@mantine/core'
import { FC } from 'react'
import { TeamActions } from './TeamActions'
import { TeamsContent } from './TeamsContent'
import { TeamsViewProps } from './types'

const MobileTeams: FC<TeamsViewProps> = ({ onOpenJoin, onOpenCreate, ...contentProps }) => (
  <>
    <Group justify="center" grow>
      <TeamActions onOpenJoin={onOpenJoin} onOpenCreate={onOpenCreate} />
    </Group>
    <TeamsContent {...contentProps} cols={1} spacing="xl" p="sm" emptyMaxWidth="90%" />
  </>
)

export default MobileTeams
