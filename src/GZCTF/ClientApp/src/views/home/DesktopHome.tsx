import { Group, Stack, Title, useMantineTheme } from '@mantine/core'
import { useViewportSize } from '@mantine/hooks'
import { mdiFlagCheckered } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC } from 'react'
import { useTranslation } from 'react-i18next'
import { PostCard } from '@Components/PostCard'
import { RecentGame } from '@Components/RecentGame'
import classes from '@Styles/Index.module.css'
import { HomeViewProps } from './types'

const DesktopHome: FC<HomeViewProps> = ({ posts, recentGames, onTogglePinned }) => {
  const { t } = useTranslation()
  const theme = useMantineTheme()
  const { height } = useViewportSize()

  const showGames = recentGames?.slice(0, Math.ceil((height - 300) / 240))

  return (
    <Stack align="center">
      <Group wrap="nowrap" gap={4} justify="space-between" align="flex-start" w="100%">
        <Stack className={classes.posts}>
          {posts?.map((post) => (
            <PostCard key={post.id} post={post} onTogglePinned={onTogglePinned} />
          ))}
        </Stack>
        <nav className={classes.wrapper}>
          <div className={classes.inner}>
            <Stack>
              <Group wrap="nowrap" gap="xs">
                <Icon path={mdiFlagCheckered} size={1.5} color={theme.colors[theme.primaryColor][4]} />
                <Title order={3}>{t('common.content.home.recent_games')}</Title>
              </Group>
              {showGames?.map((game) => (
                <RecentGame key={game.id} game={game} />
              ))}
            </Stack>
          </div>
        </nav>
      </Group>
    </Stack>
  )
}

export default DesktopHome
