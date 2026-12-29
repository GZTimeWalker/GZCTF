import { Box } from '@mantine/core'
import { FC } from 'react'
import { ProfileContent } from './ProfileContent'
import { ProfileContentProps } from './types'

const MobileProfile: FC<ProfileContentProps> = (props) => (
  <Box mt="md" p="sm">
    <ProfileContent {...props} avatarSize={64} />
  </Box>
)

export default MobileProfile
