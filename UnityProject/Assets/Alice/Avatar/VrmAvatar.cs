using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Alice.Core;
using UniGLTF;
using UniVRM10;
using UnityEngine;

namespace Alice.Avatar
{
    /// <summary>불러온 VRM 하나. 표정, 시선, 대기 동작을 UniVRM에 전달한다.</summary>
    public sealed class VrmAvatar : IDisposable
    {
        private const float ArmDownDegrees = 70f;
        private const float BreathDegrees = 1.2f;
        private const float BreathRadiansPerSecond = 1.6f;

        private static readonly Dictionary<Emotion, ExpressionKey> EmotionKeys = new Dictionary<Emotion, ExpressionKey>
        {
            { Emotion.Happy, ExpressionKey.Happy },
            { Emotion.Sad, ExpressionKey.Sad },
            { Emotion.Angry, ExpressionKey.Angry },
            { Emotion.Surprised, ExpressionKey.Surprised },
            { Emotion.Relaxed, ExpressionKey.Relaxed },
        };

        private readonly Vrm10Instance _instance;
        private readonly BlinkTimer _blink = new BlinkTimer(Environment.TickCount);
        private float _breathPhase;

        private VrmAvatar(Vrm10Instance instance, string title, string sourceVersion)
        {
            _instance = instance;
            Title = title;
            SourceVersion = sourceVersion;
            ApplyRestPose();
        }

        public string Title { get; }

        /// <summary>원본 파일의 VRM 버전. 0.x는 1.0으로 변환해서 쓴다.</summary>
        public string SourceVersion { get; }

        public int ExpressionCount => _instance.Runtime.Expression.ExpressionKeys.Count;

        /// <summary>실패하거나 취소되면 예외를 던진다. Unity 메인 스레드에서 호출한다.</summary>
        public static async Task<VrmAvatar> LoadAsync(string path, CancellationToken ct)
        {
            var problem = VrmFileInspector.Inspect(path);
            if (problem != VrmFileProblem.None)
                throw new InvalidOperationException(VrmFileInspector.Describe(problem));

            var title = "";
            var version = "1.0";
            var instance = await Vrm10.LoadPathAsync(
                path,
                canLoadVrm0X: true,
                showMeshes: false,
                vrmMetaInformationCallback: (thumbnail, meta10, meta0) =>
                {
                    title = meta10?.Name ?? meta0?.title ?? "";
                    if (meta10 == null && meta0 != null) version = "0.x";
                    if (thumbnail != null) UnityEngine.Object.Destroy(thumbnail);
                },
                ct: ct);

            try
            {
                var avatar = new VrmAvatar(instance, title, version);
                instance.GetComponent<RuntimeGltfInstance>().ShowMeshes();
                return avatar;
            }
            catch
            {
                UnityEngine.Object.Destroy(instance.gameObject);
                throw;
            }
        }

        public void LookAt(Transform target)
        {
            _instance.LookAtTargetType = VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform;
            _instance.LookAtTarget = target;
        }

        /// <summary>감정 표정을 하나만 켠다. Neutral이면 모두 끈다.</summary>
        public void SetEmotion(Emotion emotion)
        {
            var expression = _instance.Runtime.Expression;
            foreach (var pair in EmotionKeys)
                expression.SetWeight(pair.Value, pair.Key == emotion ? 1f : 0f);
        }

        public void Tick(float deltaSeconds)
        {
            _instance.Runtime.Expression.SetWeight(ExpressionKey.Blink, _blink.Tick(deltaSeconds));

            _breathPhase += deltaSeconds * BreathRadiansPerSecond;
            var spine = ControlBone(HumanBodyBones.Spine);
            if (spine != null)
                spine.localRotation = Quaternion.Euler(Mathf.Sin(_breathPhase) * BreathDegrees, 0f, 0f);
        }

        /// <summary>바닥(0)에서 머리 본까지의 높이(m).</summary>
        public float HeadHeight =>
            _instance.TryGetBoneTransform(HumanBodyBones.Head, out var head)
                ? head.position.y - _instance.transform.position.y
                : 1.4f;

        public void Dispose()
        {
            if (_instance != null) UnityEngine.Object.Destroy(_instance.gameObject);
        }

        private void ApplyRestPose()
        {
            var left = ControlBone(HumanBodyBones.LeftUpperArm);
            var right = ControlBone(HumanBodyBones.RightUpperArm);
            if (left != null) left.localRotation = Quaternion.Euler(0f, 0f, ArmDownDegrees);
            if (right != null) right.localRotation = Quaternion.Euler(0f, 0f, -ArmDownDegrees);
        }

        private Transform ControlBone(HumanBodyBones bone)
        {
            return _instance.Runtime.ControlRig?.GetBoneTransform(bone);
        }
    }
}
