import { FC } from 'react'
import { MobilePostCard } from '@Components/mobile/PostCard'
import { PostsContent } from './PostsContent'
import { PostsViewProps } from './types'

const MobilePosts: FC<PostsViewProps> = (props) => <PostsContent {...props} PostCardComponent={MobilePostCard} />

export default MobilePosts
