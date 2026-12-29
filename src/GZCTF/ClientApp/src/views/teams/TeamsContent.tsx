import { Center, Loader, SimpleGrid, Stack, Text, Title, useMantineTheme } from '@mantine/core'
import { mdiAccountMultiplePlus } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC } from 'react'
import { useTranslation } from 'react-i18next'
import { TeamCard } from '@Components/TeamCard'
import { TeamsContentProps } from './types'

export const TeamsContent: FC<TeamsContentProps> = ({
  teams,
  ready,
  userId,
  onEditTeam,
  cols,
  spacing,
  p,
  emptyMaxWidth,
}) => {
  const theme = useMantineTheme()
  const { t } = useTranslation()

  if (!ready || !teams) {
    return (
      <Center w="100%" h="80vh">
        <Loader />
      </Center>
    )
  }

  if (teams.length === 0) {
    return (
      <Center w="100%" h="80vh">
        <Stack align="center" gap="md" maw={emptyMaxWidth}>
          <Icon path={mdiAccountMultiplePlus} size={4} color={theme.colors.gray[5]} />
          <Title order={2} ta="center" style={{ wordBreak: 'break-word', hyphens: 'auto' }}>
            {t('team.content.no_team.title')}
          </Title>
          <Text size="sm" c="dimmed" ta="center" style={{ wordBreak: 'break-word', hyphens: 'auto' }}>
            {t('team.content.no_team.hint')}
          </Text>
        </Stack>
      </Center>
    )
  }

  return (
    <SimpleGrid cols={cols} spacing={spacing} p={p} w="100%">
      {teams.map((team, i) => (
        <TeamCard
          key={i}
          team={team}
          isCaptain={team.members?.some((m) => m?.captain && m.id === userId) ?? false}
          onEdit={() => onEditTeam(team)}
        />
      ))}
    </SimpleGrid>
  )
}
