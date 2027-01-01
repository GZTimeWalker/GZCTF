import { useMemo } from 'react'
import { useSWRConfig } from 'swr'
import { sortMetadataFields } from '@Utils/Metadata'
import api from '@Api'
import { OnceSWRConfig } from './useConfig'

export const usePublicMetadataFields = () => {
  const { data, error, mutate } = api.info.useInfoGetMetadataFields(OnceSWRConfig)
  const fields = useMemo(() => sortMetadataFields(data), [data])

  return { fields, error, mutate, isLoading: data === undefined && error === undefined }
}

export const useAdminMetadataFields = () => {
  const { data, error, mutate } = api.metadata.useMetadataGet(OnceSWRConfig)
  const fields = useMemo(() => sortMetadataFields(data), [data])

  return { fields, error, mutate, isLoading: data === undefined && error === undefined }
}

export const useRefreshMetadataFields = () => {
  const { mutate } = useSWRConfig()

  return async () => {
    await Promise.all([mutate('/api/metadata'), mutate('/api/admin/metadata')])
  }
}
