import { Group, Stack } from '@mantine/core'
import { FC } from 'react'
import { MobilePostCard } from '@Components/mobile/PostCard'
import { RecentGameCarousel } from '@Components/mobile/RecentGameCarousel'
import classes from '@Styles/Index.module.css'
import { HomeViewProps } from './types'

const MobileHome: FC<HomeViewProps> = ({ posts, recentGames, onTogglePinned }) => (
  <>
    {recentGames && recentGames.length > 0 && <RecentGameCarousel games={recentGames} />}
    <Stack align="center">
      <Group wrap="nowrap" gap={4} justify="space-between" align="flex-start" w="100%">
        <Stack className={classes.posts}>
          {posts?.map((post) => (
            <MobilePostCard key={post.id} post={post} onTogglePinned={onTogglePinned} />
          ))}
        </Stack>
      </Group>
    </Stack>
  </>
)

export default MobileHome
