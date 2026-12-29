import { FC, Suspense, lazy, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { PageLoading } from '@Components/PageLoading'
import { WithNavBar } from '@Components/WithNavbar'
import { useIsMobile } from '@Utils/ThemeOverride'
import { OnceSWRConfig } from '@Hooks/useConfig'
import { usePageTitle } from '@Hooks/usePageTitle'
import { useTogglePinnedPost } from '@Hooks/usePost'
import api from '@Api'
import { PostsViewProps } from './types'

const DesktopPosts = lazy(() => import('./DesktopPosts'))
const MobilePosts = lazy(() => import('./MobilePosts'))

const ITEMS_PER_PAGE = 10

const PostsPage: FC = () => {
  const { data: posts, mutate } = api.info.useInfoGetPosts(OnceSWRConfig)
  const [activePage, setPage] = useState(1)
  const isMobile = useIsMobile()

  const { t } = useTranslation()

  usePageTitle(t('post.title.index'))

  const onTogglePinned = useTogglePinnedPost(posts, mutate, () => api.info.mutateInfoGetLatestPosts())

  const totalPages = Math.ceil((posts?.length ?? 0) / ITEMS_PER_PAGE)
  const pagePosts = posts?.slice((activePage - 1) * ITEMS_PER_PAGE, activePage * ITEMS_PER_PAGE) ?? []

  const viewProps: PostsViewProps = {
    pagePosts,
    totalPages,
    activePage,
    onPageChange: setPage,
    onTogglePinned,
  }

  return (
    <WithNavBar isLoading={!posts} minWidth={0} withHeader stickyHeader>
      <Suspense fallback={<PageLoading />}>
        {isMobile ? <MobilePosts {...viewProps} /> : <DesktopPosts {...viewProps} />}
      </Suspense>
    </WithNavBar>
  )
}

export default PostsPage
