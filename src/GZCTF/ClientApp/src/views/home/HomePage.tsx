import { Stack } from '@mantine/core'
import { FC, Suspense, lazy } from 'react'
import { PageLoading } from '@Components/PageLoading'
import { WithNavBar } from '@Components/WithNavbar'
import { useIsMobile } from '@Utils/ThemeOverride'
import { useRecentGames } from '@Hooks/useGame'
import { usePageTitle } from '@Hooks/usePageTitle'
import { useTogglePinnedPost } from '@Hooks/usePost'
import api from '@Api'
import { HomeViewProps } from './types'

const DesktopHome = lazy(() => import('./DesktopHome'))
const MobileHome = lazy(() => import('./MobileHome'))

const HomePage: FC = () => {
  const { data: posts, mutate } = api.info.useInfoGetLatestPosts({
    refreshInterval: 5 * 60 * 1000,
  })

  const { recentGames } = useRecentGames()
  const isMobile = useIsMobile(900)

  const onTogglePinned = useTogglePinnedPost(posts, mutate, () => api.info.mutateInfoGetPosts())

  usePageTitle()

  const viewProps: HomeViewProps = { posts, recentGames, onTogglePinned }

  return (
    <WithNavBar minWidth={0} withFooter withHeader stickyHeader>
      <Stack justify="flex-start">
        <Suspense fallback={<PageLoading />}>
          {isMobile ? <MobileHome {...viewProps} /> : <DesktopHome {...viewProps} />}
        </Suspense>
      </Stack>
    </WithNavBar>
  )
}

export default HomePage
