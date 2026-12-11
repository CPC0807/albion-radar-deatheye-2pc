using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;

// Replacement for the Albion.Network 5.0.1 package. B only used it as a handler registry: its own
// Protocol 18 parser (Radar/Packets/Photon/PhotonParser.cs) did all the decoding and then had to
// reach into the package's private AlbionParser.handlers field by reflection to dispatch.
//
// The public surface below keeps the names B's ~60 handler files already use, so they only need
// their `using` changed. Dispatch semantics are copied from Albion.Network as measured (probe run
// 2026-12-11, see comparison.md section 7.3):
//   * handlers are tried in REVERSE registration order;
//   * the first handler that accepts the packet handles it and dispatch stops there;
//   * a PacketHandler<T> accepts every packet of type T, so the catch-all DebugHandler, which
//     Init registers first, only ever sees packets no specific handler took.
namespace VRise.Network
{
    public abstract class BaseEvent
    {
        protected BaseEvent(Dictionary<byte, object> parameters) { }
    }

    public abstract class BaseOperation
    {
        protected BaseOperation(Dictionary<byte, object> parameters) { }
    }

    public sealed class EventPacket
    {
        public EventPacket(short eventCode, Dictionary<byte, object> parameters)
        {
            EventCode = eventCode;
            Parameters = parameters;
        }

        public short EventCode { get; }
        public Dictionary<byte, object> Parameters { get; }
    }

    public sealed class RequestPacket
    {
        public RequestPacket(short operationCode, Dictionary<byte, object> parameters)
        {
            OperationCode = operationCode;
            Parameters = parameters;
        }

        public short OperationCode { get; }
        public Dictionary<byte, object> Parameters { get; }
    }

    public sealed class ResponsePacket
    {
        public ResponsePacket(short operationCode, Dictionary<byte, object> parameters)
        {
            OperationCode = operationCode;
            Parameters = parameters;
        }

        public short OperationCode { get; }
        public Dictionary<byte, object> Parameters { get; }
    }

    public interface IPacketHandler
    {
        /// <summary>Returns null when this handler does not take the packet.</summary>
        Task TryHandle(object packet);
    }

    /// <summary>Catch-all handler for every packet of type <typeparamref name="TPacket"/>.</summary>
    public abstract class PacketHandler<TPacket> : IPacketHandler
    {
        public virtual Task TryHandle(object packet) =>
            packet is TPacket typed ? OnHandleAsync(typed) ?? Task.CompletedTask : null;

        protected abstract Task OnHandleAsync(TPacket packet);
    }

    /// <summary>Compiled "new T(Dictionary&lt;byte, object&gt;)" so dispatch does not use Activator per packet.</summary>
    internal static class Factory<T>
    {
        public static readonly Func<Dictionary<byte, object>, T> Create = Build();

        private static Func<Dictionary<byte, object>, T> Build()
        {
            var ctor = typeof(T).GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                null, new[] { typeof(Dictionary<byte, object>) }, null)
                ?? throw new InvalidOperationException($"{typeof(T).Name} needs a (Dictionary<byte, object>) constructor.");
            var p = Expression.Parameter(typeof(Dictionary<byte, object>), "parameters");
            return Expression.Lambda<Func<Dictionary<byte, object>, T>>(Expression.New(ctor, p), p).Compile();
        }
    }

    public abstract class EventPacketHandler<TEvent> : IPacketHandler where TEvent : BaseEvent
    {
        private readonly int eventCode;

        protected EventPacketHandler(int eventCode)
        {
            this.eventCode = eventCode;
        }

        public Task TryHandle(object packet)
        {
            if (!(packet is EventPacket e) || e.EventCode != eventCode)
                return null;
            return OnActionAsync(Factory<TEvent>.Create(e.Parameters)) ?? Task.CompletedTask;
        }

        protected abstract Task OnActionAsync(TEvent value);
    }

    public abstract class RequestPacketHandler<TOperation> : IPacketHandler where TOperation : BaseOperation
    {
        private readonly int operationCode;

        protected RequestPacketHandler(int operationCode)
        {
            this.operationCode = operationCode;
        }

        public Task TryHandle(object packet)
        {
            if (!(packet is RequestPacket r) || r.OperationCode != operationCode)
                return null;
            return OnActionAsync(Factory<TOperation>.Create(r.Parameters)) ?? Task.CompletedTask;
        }

        protected abstract Task OnActionAsync(TOperation value);
    }

    public abstract class ResponsePacketHandler<TOperation> : IPacketHandler where TOperation : BaseOperation
    {
        private readonly int operationCode;

        protected ResponsePacketHandler(int operationCode)
        {
            this.operationCode = operationCode;
        }

        public Task TryHandle(object packet)
        {
            if (!(packet is ResponsePacket r) || r.OperationCode != operationCode)
                return null;
            return OnActionAsync(Factory<TOperation>.Create(r.Parameters)) ?? Task.CompletedTask;
        }

        protected abstract Task OnActionAsync(TOperation value);
    }

    /// <summary>The built handler chain. PhotonParser hands it decoded packets.</summary>
    public interface IPacketDispatcher
    {
        Task DispatchAsync(object packet);
    }

    public sealed class PacketDispatcher : IPacketDispatcher
    {
        private readonly IPacketHandler[] handlers; // already in try order

        internal PacketDispatcher(IPacketHandler[] handlers)
        {
            this.handlers = handlers;
        }

        public Task DispatchAsync(object packet)
        {
            foreach (var handler in handlers)
            {
                var task = handler.TryHandle(packet);
                if (task != null)
                    return task;
            }
            return Task.CompletedTask;
        }
    }

    public sealed class ReceiverBuilder
    {
        private readonly List<IPacketHandler> handlers = new List<IPacketHandler>();

        public static ReceiverBuilder Create() => new ReceiverBuilder();

        public ReceiverBuilder AddHandler<TPacket>(PacketHandler<TPacket> handler) => Add(handler);
        public ReceiverBuilder AddEventHandler<TEvent>(EventPacketHandler<TEvent> handler) where TEvent : BaseEvent => Add(handler);
        public ReceiverBuilder AddRequestHandler<TOp>(RequestPacketHandler<TOp> handler) where TOp : BaseOperation => Add(handler);
        public ReceiverBuilder AddResponseHandler<TOp>(ResponsePacketHandler<TOp> handler) where TOp : BaseOperation => Add(handler);

        private ReceiverBuilder Add(IPacketHandler handler)
        {
            handlers.Add(handler ?? throw new ArgumentNullException(nameof(handler)));
            return this;
        }

        public IPacketDispatcher Build()
        {
            var ordered = handlers.ToArray();
            Array.Reverse(ordered); // last registered is tried first, as in Albion.Network
            return new PacketDispatcher(ordered);
        }
    }
}
