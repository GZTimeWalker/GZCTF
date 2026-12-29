import { FC } from 'react'
import { PostCard } from '@Components/PostCard'
import { PostsContent } from './PostsContent'
import { PostsViewProps } from './types'

const DesktopPosts: FC<PostsViewProps> = (props) => <PostsContent {...props} PostCardComponent={PostCard} />

export default DesktopPosts
