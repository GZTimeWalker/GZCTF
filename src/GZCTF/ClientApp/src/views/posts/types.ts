import { TogglePinnedPostHandler } from '@Hooks/usePost'
import { PostInfoModel } from '@Api'

export interface PostsViewProps {
  pagePosts: PostInfoModel[]
  totalPages: number
  activePage: number
  onPageChange: (page: number) => void
  onTogglePinned: TogglePinnedPostHandler
}
