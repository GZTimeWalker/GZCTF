import {
  ActionIcon,
  Button,
  Center,
  Code,
  Group,
  Loader,
  Paper,
  ScrollArea,
  Stack,
  Text,
  TextInput,
} from '@mantine/core'
import { useClipboard, useInputState } from '@mantine/hooks'
import { useModals } from '@mantine/modals'
import { showNotification } from '@mantine/notifications'
import { mdiAccountOutline, mdiAccountSearchOutline, mdiCheck, mdiCloseCircleOutline, mdiMagnify } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { Empty } from '@Components/Empty'
import { AdminPage } from '@Components/admin/AdminPage'
import { UserDetailPanel } from '@Components/admin/UserDetailPanel'
import { UserListRow } from '@Components/admin/UserListRow'
import { getDisplayMetadataFields } from '@Utils/Metadata'
import { showErrorMsg } from '@Utils/Shared'
import { useAdminMetadataFields } from '@Hooks/useMetadata'
import api, { UserInfoModel, UserSearchMatchModel } from '@Api'
import classes from '@Styles/Users.module.css'

const ITEM_COUNT_PER_PAGE = 30
const LOAD_MORE_DISTANCE = 160

const Users: FC = () => {
  const [hint, setHint] = useInputState('')
  const [activeQuery, setActiveQuery] = useState('')
  const [refreshToken, setRefreshToken] = useState(0)
  const [searching, setSearching] = useState(false)
  const [loadingMore, setLoadingMore] = useState(false)
  const [loadMoreError, setLoadMoreError] = useState(false)
  const [disabled, setDisabled] = useState(false)
  const [users, setUsers] = useState<UserInfoModel[]>()
  const [matchMap, setMatchMap] = useState<Record<string, UserSearchMatchModel[]>>({})
  const [total, setTotal] = useState(0)
  const [searchCapped, setSearchCapped] = useState(false)
  const [selectedId, setSelectedId] = useState<string | null>(null)

  const modals = useModals()
  const { fields: metadataFields, isLoading: metadataLoading } = useAdminMetadataFields()
  const displayFields = useMemo(() => getDisplayMetadataFields(metadataFields), [metadataFields])
  const clipboard = useClipboard()
  const { t } = useTranslation()
  const listViewport = useRef<HTMLDivElement>(null)
  const sentinelRef = useRef<HTMLDivElement>(null)
  const usersRef = useRef<UserInfoModel[] | undefined>(undefined)
  const loadingMoreRef = useRef(false)
  /** Query whose data is currently displayed, used to roll back failed requests. */
  const appliedQueryRef = useRef('')
  const skipNextFetchRef = useRef(false)
  const modeVersionRef = useRef(0)
  const loadMoreVersionRef = useRef(0)
  const [sentinelVisible, setSentinelVisible] = useState(false)

  const current = users?.length ?? 0
  const hasMore = !activeQuery && users !== undefined && users.length < total

  useEffect(() => {
    usersRef.current = users
  }, [users])

  useEffect(() => {
    // Reset immediately when switching between list and search modes; a smooth scroll
    // could briefly leave the lazy-load sentinel in view and trigger extra pages.
    listViewport.current?.scrollTo({ top: 0 })
  }, [activeQuery])

  useEffect(() => {
    // A failed request rolled activeQuery back to the last applied value:
    // the displayed data already matches it, so skip the redundant fetch.
    if (skipNextFetchRef.current) {
      skipNextFetchRef.current = false
      return
    }

    let cancelled = false
    const version = ++modeVersionRef.current

    // Any pending load-more belongs to the previous list; discard its response.
    loadMoreVersionRef.current += 1
    loadingMoreRef.current = false
    setLoadingMore(false)
    setLoadMoreError(false)

    const applyUsers = (list: UserInfoModel[]) => {
      setUsers(list)
      setSelectedId((prev) => {
        if (list.length === 0) return null
        if (prev && list.some((item) => item.id === prev)) return prev
        return list[0].id ?? null
      })
    }

    const fetchData = async () => {
      setSearching(true)

      try {
        if (activeQuery) {
          const res = await api.admin.adminSearchUsers({ hint: activeQuery })
          if (cancelled || version !== modeVersionRef.current) return

          const results = res.data.data ?? []
          const nextMatchMap: Record<string, UserSearchMatchModel[]> = {}
          for (const result of results) {
            if (result.user?.id) {
              nextMatchMap[result.user.id] = result.matches ?? []
            }
          }

          appliedQueryRef.current = activeQuery
          applyUsers(results.map((result) => result.user))
          setMatchMap(nextMatchMap)
          setTotal(res.data.total ?? results.length)
          setSearchCapped(results.length >= ITEM_COUNT_PER_PAGE)
        } else {
          const res = await api.admin.adminUsers({
            count: ITEM_COUNT_PER_PAGE,
            skip: 0,
          })
          if (cancelled || version !== modeVersionRef.current) return

          const list = res.data.data ?? []
          appliedQueryRef.current = ''
          applyUsers(list)
          setMatchMap({})
          setTotal(res.data.total ?? 0)
          setSearchCapped(false)
        }
      } catch (err) {
        if (!cancelled && version === modeVersionRef.current) {
          showErrorMsg(err, t)

          const appliedQuery = appliedQueryRef.current
          if (activeQuery !== appliedQuery) {
            skipNextFetchRef.current = true
            setActiveQuery(appliedQuery)
          }
        }
      } finally {
        if (!cancelled && version === modeVersionRef.current) setSearching(false)
      }
    }

    fetchData()

    return () => {
      cancelled = true
    }
  }, [activeQuery, refreshToken, t])

  const loadMore = useCallback(async () => {
    if (activeQuery || searching || loadingMoreRef.current || !usersRef.current) return
    if (usersRef.current.length >= total) return

    const version = ++loadMoreVersionRef.current
    const skip = usersRef.current.length
    loadingMoreRef.current = true
    setLoadingMore(true)
    setLoadMoreError(false)

    try {
      const res = await api.admin.adminUsers({ count: ITEM_COUNT_PER_PAGE, skip })
      if (version !== loadMoreVersionRef.current) return

      const next = res.data.data ?? []
      setUsers((prev) => {
        const base = prev ?? []
        const seen = new Set(base.map((item) => item.id))
        const appended = next.filter((item) => item.id && !seen.has(item.id))
        return appended.length === 0 ? base : [...base, ...appended]
      })
      setTotal((prev) => (next.length === 0 ? Math.min(prev, skip) : (res.data.total ?? prev)))
    } catch (err) {
      if (version === loadMoreVersionRef.current) {
        showErrorMsg(err, t)
        setLoadMoreError(true)
      }
    } finally {
      if (version === loadMoreVersionRef.current) {
        loadingMoreRef.current = false
        setLoadingMore(false)
      }
    }
  }, [activeQuery, searching, t, total])

  useEffect(() => {
    const root = listViewport.current
    const target = hasMore ? sentinelRef.current : null
    if (!root || !target) return

    const observer = new IntersectionObserver(
      (entries) => {
        const lastEntry = entries[entries.length - 1]
        setSentinelVisible(Boolean(lastEntry?.isIntersecting))
      },
      { root, rootMargin: `0px 0px ${LOAD_MORE_DISTANCE}px 0px` }
    )
    observer.observe(target)
    return () => observer.disconnect()
  }, [activeQuery, hasMore, searching])

  useEffect(() => {
    if (!sentinelVisible || !hasMore || activeQuery || searching || loadingMore || loadMoreError) return

    // The observer state may lag behind layout changes after appending a page;
    // only continue auto-loading while the sentinel is still near the viewport.
    const viewport = listViewport.current
    const sentinel = sentinelRef.current
    if (viewport && sentinel) {
      const viewportRect = viewport.getBoundingClientRect()
      const sentinelRect = sentinel.getBoundingClientRect()
      if (sentinelRect.top > viewportRect.bottom + LOAD_MORE_DISTANCE) return
    }

    void loadMore()
  }, [activeQuery, hasMore, loadMore, loadMoreError, loadingMore, searching, sentinelVisible])

  const selectedUser = useMemo(() => {
    if (!users || users.length === 0) return null
    return users.find((item) => item.id === selectedId) ?? users[0]
  }, [users, selectedId])

  const onSearch = () => {
    const query = hint.trim()
    if (!query) {
      if (activeQuery) setActiveQuery('')
      return
    }

    if (query === activeQuery) {
      setRefreshToken((prev) => prev + 1)
    } else {
      setActiveQuery(query)
    }
  }

  const onClearSearch = () => {
    setHint('')
    if (activeQuery) setActiveQuery('')
  }

  const onRetryLoadMore = () => {
    setLoadMoreError(false)
    void loadMore()
  }

  const onSelectUser = (id: string) => {
    if (id === selectedUser?.id) return
    setSelectedId(id)
  }

  const onToggleActive = async (user: UserInfoModel) => {
    if (!user.id) return
    const userId = user.id

    setDisabled(true)

    try {
      const nextConfirmed = !user.emailConfirmed
      await api.admin.adminUpdateUserInfo(userId, { emailConfirmed: nextConfirmed })
      setUsers((prev) => prev?.map((item) => (item.id === userId ? { ...item, emailConfirmed: nextConfirmed } : item)))
    } catch (e) {
      showErrorMsg(e, t)
    } finally {
      setDisabled(false)
    }
  }

  const onResetPassword = async (user: UserInfoModel) => {
    if (!user.id) return
    const userId = user.id

    setDisabled(true)
    try {
      const res = await api.admin.adminResetPassword(userId)

      modals.openModal({
        title: t('admin.content.users.reset.title', {
          name: user.userName,
        }),
        closeButtonProps: { 'aria-label': t('common.modal.close') },

        children: (
          <Stack gap="md">
            <Text>
              <Trans i18nKey="admin.content.users.reset.content" />
            </Text>
            <Text fw="bold" ff="monospace">
              {res.data}
            </Text>
            <Button
              onClick={() => {
                clipboard.copy(res.data)
                showNotification({
                  message: t('admin.notification.users.password_copied'),
                  color: 'teal',
                  icon: <Icon path={mdiCheck} size={1} />,
                })
              }}
            >
              {t('common.button.copy')}
            </Button>
          </Stack>
        ),
      })
    } catch (err: any) {
      showErrorMsg(err, t)
    } finally {
      setDisabled(false)
    }
  }

  const onDelete = async (user: UserInfoModel) => {
    if (!user.id) return
    const userId = user.id

    setDisabled(true)
    try {
      await api.admin.adminDeleteUser(userId)
      showNotification({
        message: t('admin.notification.users.deleted', {
          name: user.userName,
        }),
        color: 'teal',
        icon: <Icon path={mdiCheck} size={1} />,
      })

      const currentList = users ?? []
      const latestList = usersRef.current ?? currentList
      const index = latestList.findIndex((item) => item.id === userId)
      const remaining = latestList.filter((item) => item.id !== userId)
      const nextId = remaining[Math.min(Math.max(index, 0), remaining.length - 1)]?.id ?? null

      setUsers(remaining)
      setMatchMap((prev) => {
        const next = { ...prev }
        delete next[userId]
        return next
      })

      // Only move the selection when the deleted user is still the selected one;
      // a selection made while the request was in flight must be preserved.
      setSelectedId((prev) => (prev === userId ? nextId : prev))

      // Cancel any in-flight load-more request so its offset cannot race with the deletion.
      loadMoreVersionRef.current += 1
      loadingMoreRef.current = false
      setLoadingMore(false)
      setLoadMoreError(false)

      const nextTotal = Math.max(0, total - 1)
      setTotal(nextTotal)

      if (activeQuery || (remaining.length === 0 && nextTotal > 0)) {
        setRefreshToken((prev) => prev + 1)
      }
    } catch (e: any) {
      showErrorMsg(e, t)
    } finally {
      setDisabled(false)
    }
  }

  const onSaved = (user: UserInfoModel) => {
    setUsers((prev) => prev?.map((item) => (item.id === user.id ? { ...item, ...user } : item)))
    // Search results depend on the edited fields; refresh only search mode.
    if (activeQuery) setRefreshToken((prev) => prev + 1)
  }

  return (
    <AdminPage
      isLoading={!users || metadataLoading}
      head={
        <>
          <Group gap="xs" wrap="nowrap" style={{ flex: '1 1 auto', minWidth: 0 }}>
            <TextInput
              style={{ flex: '1 1 auto', minWidth: 0, maxWidth: 440 }}
              leftSection={<Icon path={mdiMagnify} size={1} />}
              placeholder={t('admin.placeholder.users.search')}
              aria-label={t('admin.placeholder.users.search')}
              value={hint}
              onChange={setHint}
              onKeyDown={(e) => {
                if (e.key === 'Enter') onSearch()
              }}
              rightSection={
                hint ? (
                  <ActionIcon
                    variant="subtle"
                    color="gray"
                    size="sm"
                    aria-label={t('common.button.clear')}
                    onClick={onClearSearch}
                  >
                    <Icon path={mdiCloseCircleOutline} size={0.9} />
                  </ActionIcon>
                ) : null
              }
              rightSectionWidth={hint ? 36 : undefined}
            />
            <Button loading={searching} onClick={onSearch} style={{ flexShrink: 0 }}>
              {t('admin.button.users.search')}
            </Button>
          </Group>
          <Group justify="right" gap="xs" wrap="nowrap" style={{ flexShrink: 0 }}>
            {activeQuery && searchCapped ? (
              <Text fw="bold" size="sm" c="orange" data-user-stats>
                {t('admin.content.users.search_capped', { count: current })}
              </Text>
            ) : (
              <Text fw="bold" size="sm" data-user-stats>
                <Trans
                  i18nKey="admin.content.users.stats"
                  values={{
                    current,
                    total,
                  }}
                >
                  _<Code>_</Code>_
                </Trans>
              </Text>
            )}
          </Group>
        </>
      }
    >
      <div className={classes.layout}>
        <Paper shadow="md" p={0} className={classes.panel} data-panel="list">
          <div className={classes.listHeader}>
            <Text
              size="sm"
              fw={700}
              c={activeQuery ? 'blue' : undefined}
              truncate
              className={classes.listTitle}
              title={
                activeQuery
                  ? t('admin.content.users.search_title', { hint: activeQuery })
                  : t('admin.content.users.list_title')
              }
            >
              {activeQuery
                ? t('admin.content.users.search_title', { hint: activeQuery })
                : t('admin.content.users.list_title')}
            </Text>
            {searching && <Loader size="xs" data-list-loading aria-hidden />}
          </div>
          <div className={classes.listBody}>
            <ScrollArea
              h="100%"
              type="auto"
              scrollbarSize={8}
              offsetScrollbars
              scrollbars="y"
              viewportRef={listViewport}
            >
              <div className={classes.listStack}>
                {users && users.length > 0 ? (
                  users.map((user) => (
                    <UserListRow
                      key={user.id}
                      user={user}
                      selected={user.id === selectedUser?.id}
                      matches={user.id ? matchMap[user.id] : undefined}
                      searchQuery={activeQuery}
                      metadataFields={metadataFields}
                      displayFields={displayFields}
                      onSelect={onSelectUser}
                    />
                  ))
                ) : (
                  <div className={classes.listEmpty} data-user-empty="list">
                    <Empty
                      mdiPath={activeQuery ? mdiAccountSearchOutline : mdiAccountOutline}
                      iconSize={2.5}
                      fontSize="sm"
                      description={
                        activeQuery
                          ? t('admin.content.users.search_empty', { hint: activeQuery })
                          : t('common.content.no_data')
                      }
                    />
                  </div>
                )}
              </div>
              {!activeQuery && users && users.length > 0 && (hasMore || loadingMore || loadMoreError) && (
                <div className={classes.listFooter} data-list-more={hasMore ? 'true' : undefined}>
                  <div className={classes.listFooterStatus}>
                    {loadingMore && <Loader size="xs" data-list-loading-more aria-hidden />}
                    {!loadingMore && loadMoreError && (
                      <Button variant="subtle" size="xs" onClick={onRetryLoadMore} data-list-retry>
                        {t('common.button.retry')}
                      </Button>
                    )}
                  </div>
                  <div ref={sentinelRef} className={classes.listSentinel} aria-hidden />
                </div>
              )}
            </ScrollArea>
          </div>
        </Paper>
        <Paper shadow="md" p={0} className={classes.panel} data-panel="detail">
          {selectedUser ? (
            <UserDetailPanel
              user={selectedUser}
              metadataFields={metadataFields}
              metadataLoading={metadataLoading}
              disabled={disabled}
              onToggleActive={onToggleActive}
              onResetPassword={onResetPassword}
              onDelete={onDelete}
              onSaved={onSaved}
            />
          ) : (
            <Center className={classes.detailEmpty} data-user-empty="detail">
              <Empty
                mdiPath={activeQuery ? mdiAccountSearchOutline : mdiAccountOutline}
                iconSize={3}
                fontSize="sm"
                description={
                  activeQuery
                    ? t('admin.content.users.search_empty', { hint: activeQuery })
                    : t('admin.content.users.select_prompt')
                }
              />
            </Center>
          )}
        </Paper>
      </div>
    </AdminPage>
  )
}

export default Users
