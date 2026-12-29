import { ProfileUpdateModel, UserInfoModel } from '@Api'

export interface ProfileContentProps {
  user?: UserInfoModel
  profile: ProfileUpdateModel
  disabled: boolean
  avatarSize?: number
  onProfileChange: (profile: ProfileUpdateModel) => void
  onOpenDropzone: () => void
  onOpenMailEdit: () => void
  onOpenPasswordChange: () => void
  onOpenPasskeys: () => void
  onSaveProfile: () => void
}
