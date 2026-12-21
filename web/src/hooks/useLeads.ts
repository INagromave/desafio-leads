import { useInfiniteQuery, useMutation, useQueryClient, type InfiniteData } from '@tanstack/react-query'
import { leadsApi, type Cursor, type InvitedLead, type LeadDecision, type Page } from '../api/leads'

export const leadKeys = {
  all: ['leads'] as const,
  invited: ['leads', 'invited'] as const,
  accepted: ['leads', 'accepted'] as const,
}

type Pages<T> = InfiniteData<Page<T>, Cursor>

/** The pages loaded so far, as a single list. */
function usePagedLeads<T>(queryKey: readonly string[], fetchPage: (cursor: Cursor) => Promise<Page<T>>) {
  return useInfiniteQuery({
    queryKey,
    queryFn: ({ pageParam }) => fetchPage(pageParam),
    initialPageParam: null as Cursor,
    getNextPageParam: (lastPage) => lastPage.nextCursor,
    select: (data: Pages<T>) => data.pages.flatMap((page) => page.items),
  })
}

export const useInvitedLeads = () => usePagedLeads(leadKeys.invited, leadsApi.invited)

export const useAcceptedLeads = () => usePagedLeads(leadKeys.accepted, leadsApi.accepted)

interface DecideVariables {
  id: number
  decision: LeadDecision
}

/**
 * Accept or decline a lead. The card leaves the Invited list immediately (optimistic update);
 * if the API refuses, the list is restored and the error is exposed for the UI to show.
 */
export function useDecideLead() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ id, decision }: DecideVariables) => leadsApi.decide(id, decision),

    onMutate: async ({ id }) => {
      await queryClient.cancelQueries({ queryKey: leadKeys.invited })
      const previous = queryClient.getQueryData<Pages<InvitedLead>>(leadKeys.invited)
      queryClient.setQueryData<Pages<InvitedLead>>(leadKeys.invited, (data) =>
        data && {
          ...data,
          pages: data.pages.map((page) => ({ ...page, items: page.items.filter((lead) => lead.id !== id) })),
        },
      )
      return { previous }
    },

    onError: (_error, _variables, context) => {
      if (context?.previous) {
        queryClient.setQueryData(leadKeys.invited, context.previous)
      }
    },

    // Both tabs can change (accepted price, a lead decided elsewhere): refetch from the server.
    onSettled: () => queryClient.invalidateQueries({ queryKey: leadKeys.all }),
  })
}
