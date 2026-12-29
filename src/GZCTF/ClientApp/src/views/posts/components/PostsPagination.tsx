import { Group, Pagination } from '@mantine/core'
import { FC } from 'react'

interface PostsPaginationProps {
  total: number
  value: number
  onChange: (page: number) => void
}

export const PostsPagination: FC<PostsPaginationProps> = ({ total, value, onChange }) => (
  <Pagination.Root total={total} siblings={3} value={value} onChange={onChange} mb="xl">
    <Group gap={5} justify="flex-end">
      <Pagination.First />
      <Pagination.Previous />
      <Pagination.Items />
      <Pagination.Next />
      <Pagination.Last />
    </Group>
  </Pagination.Root>
)
