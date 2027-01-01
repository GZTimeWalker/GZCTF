import { FC } from 'react'
import { Navigate } from 'react-router'

const MetadataRedirect: FC = () => <Navigate to="/admin/settings/metadata" replace />

export default MetadataRedirect
