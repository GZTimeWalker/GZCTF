import { Dispatch, SetStateAction } from 'react'
import { PostEditModel } from '@Api'

export interface PostEditViewProps {
  post: PostEditModel
  setPost: Dispatch<SetStateAction<PostEditModel>>
  tags: string[]
  disabled: boolean
  isNew: boolean
  canManage: boolean
  onUpdate: () => void
  onRequestDelete: () => void
  onRequestGoto: () => void
}
