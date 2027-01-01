import { ProfileUpdateModel, UserInfoModel, UserMetadataField } from '@Api'

export interface ProfileContentProps {
  user?: UserInfoModel
  profile: ProfileUpdateModel
  metadataFields?: UserMetadataField[]
  disabled: boolean
  avatarSize?: number
  metadataErrors?: Record<string, string>
  onProfileChange: (profile: ProfileUpdateModel) => void
  onOpenDropzone: () => void
  onOpenMailEdit: () => void
  onOpenPasswordChange: () => void
  onOpenPasskeys: () => void
  onSaveProfile: () => void
}
