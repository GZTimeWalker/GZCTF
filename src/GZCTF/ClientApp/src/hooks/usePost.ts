import { useTranslation } from 'react-i18next'
import { showErrorMsg } from '@Utils/Shared'
import api, { PostInfoModel } from '@Api'

export type TogglePinnedPostHandler = (post: PostInfoModel, setDisabled: (value: boolean) => void) => Promise<void>

export const useTogglePinnedPost = (
  posts: PostInfoModel[] | undefined,
  mutate: (data: PostInfoModel[]) => void,
  onSynced?: () => void
): TogglePinnedPostHandler => {
  const { t } = useTranslation()

  return async (post, setDisabled) => {
    setDisabled(true)

    try {
      const res = await api.edit.editUpdatePost(post.id, {
        isPinned: !post.isPinned,
      })
      const others = posts?.filter((p) => p.id !== post.id) ?? []
      const pinned = others.filter((p) => p.isPinned)
      const unpinned = others.filter((p) => !p.isPinned)
      mutate(post.isPinned ? [...pinned, { ...res.data }, ...unpinned] : [{ ...res.data }, ...pinned, ...unpinned])
      onSynced?.()
    } catch (e) {
      showErrorMsg(e, t)
    } finally {
      setDisabled(false)
    }
  }
}
