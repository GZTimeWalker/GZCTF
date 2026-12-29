import { TogglePinnedPostHandler } from '@Hooks/usePost'
import { BasicGameInfoModel, PostInfoModel } from '@Api'

export interface HomeViewProps {
  posts?: PostInfoModel[]
  recentGames?: BasicGameInfoModel[]
  onTogglePinned: TogglePinnedPostHandler
}
