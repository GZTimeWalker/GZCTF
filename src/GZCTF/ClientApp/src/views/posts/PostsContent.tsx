import { Stack } from '@mantine/core'
import { ComponentType, FC } from 'react'
import { PostCardProps } from '@Components/PostCard'
import { PostsCreateButton } from './components/PostsCreateButton'
import { PostsPagination } from './components/PostsPagination'
import { PostsViewProps } from './types'

interface PostsContentProps extends PostsViewProps {
  PostCardComponent: ComponentType<PostCardProps>
}

export const PostsContent: FC<PostsContentProps> = ({
  pagePosts,
  totalPages,
  activePage,
  onPageChange,
  onTogglePinned,
  PostCardComponent,
}) => (
  <>
    <Stack justify="space-between" mih="calc(100vh - 78px)">
      <Stack>
        {pagePosts.map((post) => (
          <PostCardComponent key={post.id} post={post} onTogglePinned={onTogglePinned} />
        ))}
      </Stack>
      <PostsPagination total={totalPages} value={activePage} onChange={onPageChange} />
    </Stack>
    <PostsCreateButton />
  </>
)
