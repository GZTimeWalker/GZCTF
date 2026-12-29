import { Center, Paper } from '@mantine/core'
import { FC } from 'react'
import { ProfileContent } from './ProfileContent'
import { ProfileContentProps } from './types'

const DesktopProfile: FC<ProfileContentProps> = (props) => (
  <Center h="100vh">
    <Paper w="55%" maw={600} shadow="sm" p="5%">
      <ProfileContent {...props} avatarSize={80} />
    </Paper>
  </Center>
)

export default DesktopProfile
