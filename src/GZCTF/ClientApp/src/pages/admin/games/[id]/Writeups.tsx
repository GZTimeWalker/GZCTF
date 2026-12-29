import { Button, Center, Group, Loader, ScrollArea, Select, Stack, Text, Title } from '@mantine/core'
import { mdiFolderDownloadOutline } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, Suspense, lazy, useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useParams } from 'react-router'
import { SelectOptionText } from '@Components/SelectOptionText'
import { TeamWriteupCard } from '@Components/admin/TeamWriteupCard'
import { WithGameEditTab } from '@Components/admin/WithGameEditTab'
import { OnceSWRConfig } from '@Hooks/useConfig'
import api, { WriteupInfo } from '@Api'

const PDFViewer = lazy(() => import('@Components/admin/PDFViewer').then((module) => ({ default: module.PDFViewer })))

const GameWriteups: FC = () => {
  const { id } = useParams()
  const numId = parseInt(id ?? '-1')
  const [pickedWriteup, setPickedWriteup] = useState<WriteupInfo>()
  const [selectedDivision, setSelectedDivision] = useState<string>('')

  const { data } = api.admin.useAdminWriteups(numId, OnceSWRConfig)
  const { t } = useTranslation()

  const writeups = useMemo(() => data?.writeups ?? [], [data?.writeups])

  const { divisions, divisionOptions } = useMemo(() => {
    const rawDivisions = data?.divisions ?? {}
    const divisions = Object.fromEntries(Object.entries(rawDivisions).map(([k, v]) => [parseInt(k), v]))
    const divisionOptions = [
      { value: '', label: t('game.label.score_table.all_teams') },
      ...Object.entries(divisions).map(([id, name]) => ({ value: id.toString(), label: name })),
    ]
    return { divisions, divisionOptions }
  }, [data?.divisions, t])

  const filteredWriteups = useMemo(() => {
    const div = parseInt(selectedDivision)
    return selectedDivision ? writeups.filter((w) => w.divisionId === div) : writeups
  }, [selectedDivision, writeups])

  // keep the explicit pick while it is part of the filtered list, fall back to the first entry
  const selected =
    pickedWriteup && filteredWriteups.some((w) => w.id === pickedWriteup.id) ? pickedWriteup : filteredWriteups[0]

  return (
    <WithGameEditTab
      headProps={{ justify: 'apart' }}
      contentPos="right"
      head={
        <Button
          fullWidth
          w="15rem"
          leftSection={<Icon path={mdiFolderDownloadOutline} size={1} />}
          onClick={() => window.open(`/api/admin/writeups/${id}/all`, '_blank')}
        >
          {t('admin.button.writeups.download_all')}
        </Button>
      }
    >
      <Group wrap="nowrap" align="flex-start" justify="space-between">
        {!filteredWriteups?.length || !selected ? (
          <Center w="100%" mih="calc(100vh - 180px)">
            <Stack gap={0}>
              <Title order={2}>{t('admin.content.games.writeups.empty.title')}</Title>
              <Text>{t('admin.content.games.writeups.empty.description')}</Text>
            </Stack>
          </Center>
        ) : (
          <Stack pos="relative" mt="-3rem" w="calc(100% - 120px)">
            <Suspense
              fallback={
                <Center h="calc(100vh - 110px)">
                  <Loader />
                </Center>
              }
            >
              <PDFViewer url={selected?.url} height="calc(100vh - 110px)" />
            </Suspense>
          </Stack>
        )}
        <Stack gap="sm" miw="15rem" maw="15rem" h="calc(100vh - 110px - 3rem)">
          <Select
            data={divisionOptions}
            renderOption={({ option }) => <SelectOptionText label={option.label} />}
            value={selectedDivision}
            onChange={(value) => setSelectedDivision(value ?? '')}
          />
          <ScrollArea type="never" style={{ flex: 1 }}>
            <Stack gap="sm">
              {filteredWriteups?.map((writeup) => (
                <TeamWriteupCard
                  key={writeup.id}
                  writeup={writeup}
                  selected={selected?.id === writeup.id}
                  onClick={() => setPickedWriteup(writeup)}
                  divisionName={writeup.divisionId ? divisions[writeup.divisionId] : undefined}
                />
              ))}
            </Stack>
          </ScrollArea>
        </Stack>
      </Group>
    </WithGameEditTab>
  )
}

export default GameWriteups
